using System.IO.Compression;
using System.Text;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace AgentBridge.Files.Tests;

/// <summary>Проверки определения форматов, извлечения текста и границ чтения.</summary>
public class FileInspectorTests
{
    private const string PIXEL = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";

    /// <summary>Создаёт минимальный ZIP в памяти.</summary>
    private static byte[] Package(params (string Name, string Value)[] files)
    {
        using MemoryStream data = new();

        using (ZipArchive archive = new(data, ZipArchiveMode.Create, true))
        {
            foreach ((string name, string value) in files)
            {
                using StreamWriter writer = new(archive.CreateEntry(name).Open());

                writer.Write(value);
            }
        }

        return data.ToArray();
    }

    /// <summary>Имя не задаёт формат. Читаются абзацы и ячейки таблиц.</summary>
    [Fact]
    public void ReadsWordContent()
    {
        // Arrange
        byte[] file = Package(("word/document.xml", """
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
            <w:body><w:p><w:r><w:t>Договор</w:t><w:br/><w:t>№7</w:t></w:r></w:p>
            <w:tbl><w:tr><w:tc><w:p><w:r><w:t>Оплата</w:t></w:r></w:p></w:tc>
            <w:tc><w:p><w:r><w:t>до 15 мая</w:t></w:r></w:p></w:tc></w:tr></w:tbl>
            </w:body></w:document>
            """), ("word/styles.xml", "<p><t>Стиль</t></p>"));

        // Act
        FileReport report = FileInspector.Inspect("1.bin", file, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("DOCX", report.Format);
        FilePart body = Assert.Single(report.Parts);
        Assert.False(body.Truncated);
        Assert.StartsWith("Договор\n№7\nОплата", body.Text);
        Assert.Contains("\tдо 15 мая", body.Text);
        Assert.DoesNotContain("Стиль", body.Text);
        Assert.Contains("15 мая", report.Search("ОПЛАТА", 0));
    }

    /// <summary>Разделяет слайды и упорядочивает их по номерам.</summary>
    [Fact]
    public void ReadsPowerPoint()
    {
        // Arrange
        byte[] data = Package(("ppt/presentation.xml", "<p/>"),
            ("ppt/slides/slide10.xml", "<s><t>Last</t></s>"), ("ppt/slides/slide2.xml", "<s><t>First</t></s>"),
            ("ppt/notesSlides/notesSlide2.xml", "<s><t>Notes</t></s>"));

        // Act
        FileReport report = FileInspector.Inspect("1.pptx", data, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("PPTX", report.Format);
        Assert.Equal("[slide2.xml]\nFirst\n[slide10.xml]\nLast", Assert.Single(report.Parts).Text);
    }

    /// <summary>Проверяет текстовую страницу PDF без внешних шрифтов.</summary>
    [Fact]
    public void ReadsPdf()
    {
        // Arrange
        using PdfDocumentBuilder builder = new();

        PdfDocumentBuilder.AddedFont font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(250, 300).AddText("Example", 14, new PdfPoint(20, 200), font);

        // Act
        FileReport report = FileInspector.Inspect("test.pdf", builder.Build(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("PDF", report.Format);
        Assert.Equal(new FilePart("test.pdf", "PDF", "[Страница 1]\nExample"), Assert.Single(report.Parts));
    }

    /// <summary>Для страниц без текста извлекает до трёх встроенных изображений.</summary>
    [Fact]
    public void ReadsScannedPagesWithinBudget()
    {
        // Arrange
        using PdfDocumentBuilder builder = new();

        byte[] png = Convert.FromBase64String(PIXEL);
        for (int i = 0; i < 4; i++)
        {
            builder.AddPage(250, 300).AddPng(png, new PdfRectangle(0, 0, 250, 300));
        }

        List<(int Page, string Mime, byte[] Bytes)> scans = [];

        // Act
        FileReport report = FileInspector.Inspect("scan.pdf", builder.Build(), TestContext.Current.CancellationToken,
            (page, mime, bytes) => scans.Add((page, mime, bytes)));

        // Assert
        Assert.Equal([1, 2, 3], scans.Select(scan => scan.Page));
        Assert.All(scans, scan =>
        {
            Assert.Equal("image/png", scan.Mime);
            Assert.Equal(scan.Mime, FileInspector.ImageMime(scan.Bytes));
        });

        Assert.True(Assert.Single(report.Parts).Truncated);
    }

    /// <summary>Страница с текстом и картинкой не считается сканом. Без обработчика вторая страница пропускается.</summary>
    [Fact]
    public void ReadsMixedPdf()
    {
        // Arrange
        using PdfDocumentBuilder builder = new();

        byte[] png = Convert.FromBase64String(PIXEL);
        PdfDocumentBuilder.AddedFont font = builder.AddStandard14Font(Standard14Font.Helvetica);
        PdfPageBuilder first = builder.AddPage(250, 300);
        first.AddText("First", 14, new PdfPoint(20, 200), font);
        first.AddPng(png, new PdfRectangle(0, 0, 50, 50));
        builder.AddPage(250, 300).AddPng(png, new PdfRectangle(0, 0, 250, 300));
        byte[] data = builder.Build();
        List<int> pages = [];
        CancellationToken token = TestContext.Current.CancellationToken;

        // Act
        FileReport full = FileInspector.Inspect("scan.bin", data, token, (page, _, _) => pages.Add(page));
        FileReport partial = FileInspector.Inspect("scan.bin", data, token);

        // Assert
        Assert.Equal([2], pages);
        Assert.False(Assert.Single(full.Parts).Truncated);
        Assert.Contains("[Страница 1]\nFirst", full.Text);
        Assert.Contains("[Страница 2, вложенное изображение 1]", full.Text);
        Assert.Equal(new FilePart("scan.bin", "PDF", "[Страница 1]\nFirst", true), Assert.Single(partial.Parts));
    }

    /// <summary>Не выбирает одну из нескольких картинок произвольно и не выдаёт пустой результат за текст.</summary>
    [Fact]
    public void RejectsAmbiguousScans()
    {
        // Arrange
        using PdfDocumentBuilder builder = new();

        byte[] png = Convert.FromBase64String(PIXEL);
        PdfPageBuilder page = builder.AddPage(250, 300);
        page.AddPng(png, new PdfRectangle(0, 0, 50, 50));
        page.AddPng(png, new PdfRectangle(50, 50, 100, 100));
        byte[] data = builder.Build();
        List<int> pages = [];

        // Act
        Action inspect = () => FileInspector.Inspect("scan.pdf", data, TestContext.Current.CancellationToken,
            (number, _, _) => pages.Add(number));

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
        Assert.Empty(pages);
    }

    /// <summary>Отмена в обработчике первого скана останавливает чтение до следующего вызова.</summary>
    [Fact]
    public void CancelsDuringPdfExtraction()
    {
        // Arrange
        using PdfDocumentBuilder builder = new();
        using CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        byte[] png = Convert.FromBase64String(PIXEL);
        builder.AddPage(250, 300).AddPng(png, new PdfRectangle(0, 0, 250, 300));
        builder.AddPage(250, 300).AddPng(png, new PdfRectangle(0, 0, 250, 300));
        byte[] data = builder.Build();
        List<int> pages = [];

        // Act
        Action inspect = () => FileInspector.Inspect("scan.pdf", data, source.Token, (page, _, _) =>
        {
            pages.Add(page);
            source.Cancel();
        });

        // Assert
        OperationCanceledException error = Assert.Throws<OperationCanceledException>(inspect);
        Assert.Equal(source.Token, error.CancellationToken);
        Assert.Equal([1], pages);
    }

    /// <summary>Последняя разрешённая страница читается, лишняя приводит к отказу всего документа.</summary>
    [Fact]
    public void EnforcesPdfPageLimit()
    {
        // Arrange
        byte[] allowed = PdfWithPages(500);
        byte[] excess = PdfWithPages(501);
        CancellationToken token = TestContext.Current.CancellationToken;

        // Act
        FileReport report = FileInspector.Inspect("allowed.pdf", allowed, token);
        Action inspect = () => FileInspector.Inspect("excess.pdf", excess, token);

        // Assert
        Assert.Contains("[Страница 500]\nLast", report.Text);
        Assert.True(Assert.Single(report.Parts).Truncated);
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Создаёт независимый PDF с маркером на последней странице.</summary>
    private static byte[] PdfWithPages(int count)
    {
        using PdfDocumentBuilder builder = new();

        PdfDocumentBuilder.AddedFont font = builder.AddStandard14Font(Standard14Font.Helvetica);
        for (int i = 1; i < count; i++)
        {
            builder.AddPage(100, 100);
        }

        builder.AddPage(100, 100).AddText("Last", 10, new PdfPoint(10, 50), font);

        return builder.Build();
    }

    /// <summary>Читает абзацы, переносы, табуляцию и текст вложенных элементов OpenDocument.</summary>
    [Fact]
    public void ReadsOpenDocument()
    {
        // Arrange
        byte[] package = Package(("mimetype", "application/vnd.oasis.opendocument.text"), ("content.xml", """
            <office:document-content xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0"
                xmlns:text="urn:oasis:names:tc:opendocument:xmlns:text:1.0">
              <office:body><office:text>
                <text:p>Цена<text:tab/><text:span>15</text:span><text:line-break/>рублей</text:p>
                <text:p>Конец</text:p>
              </office:text></office:body>
            </office:document-content>
            """), ("styles.xml", "<styles>служебное</styles>"));

        // Act
        FileReport report = FileInspector.Inspect("file.zip", package, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("OpenDocument", report.Format);
        Assert.Equal(new FilePart("file.zip", "OpenDocument", "Цена\t15\nрублей\nКонец"), Assert.Single(report.Parts));
    }

    /// <summary>Обычный XML со списком товаров не должен скрывать остальные записи ZIP.</summary>
    [Fact]
    public void KeepsUnrelatedContentXmlInZip()
    {
        // Arrange
        byte[] archive = Package(("content.xml", "<catalog><item>Чай</item></catalog>"), ("readme.txt", "Склад"));

        // Act
        FileReport report = FileInspector.Inspect("catalog.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Zip", report.Format);
        Assert.Equal("<catalog><item>Чай</item></catalog>", report.Read(0, 1));
        Assert.Equal("Склад", report.Read(0, 2));
    }

    /// <summary>Имя записи не требует корректного XML в архиве без признаков офисного документа.</summary>
    [Fact]
    public void KeepsPlainTextNamedContentXmlInZip()
    {
        // Arrange
        byte[] archive = Package(("content.xml", "plain"), ("readme.txt", "notes"));

        // Act
        FileReport report = FileInspector.Inspect("catalog.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Zip", report.Format);
        Assert.Equal("plain", report.Read(0, 1));
        Assert.Equal("notes", report.Read(0, 2));
    }

    /// <summary>Повреждение заявленного OpenDocument не открывает его внутренние файлы как обычный ZIP.</summary>
    [Fact]
    public void RejectsDamagedOpenDocument()
    {
        // Arrange
        byte[] archive = Package(("mimetype", "application/vnd.oasis.opendocument.text"), ("content.xml", "broken"));

        // Act
        Action inspect = () => FileInspector.Inspect("file.odt", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Не выдаёт уже извлечённый текст за успешный результат при обрыве или чрезмерной глубине XML.</summary>
    [Fact]
    public void RejectsBrokenAndDeepWordXml()
    {
        // Arrange
        byte[] broken = Package(("word/document.xml", "<p><t>начало</t>"));
        string deep = string.Concat(Enumerable.Repeat("<s>", 129)) + "<t>внутри</t>" +
            string.Concat(Enumerable.Repeat("</s>", 129));
        byte[] nested = Package(("word/document.xml", deep));
        CancellationToken token = TestContext.Current.CancellationToken;

        // Act
        Action readBroken = () => FileInspector.Inspect("broken.docx", broken, token);
        Action readNested = () => FileInspector.Inspect("deep.docx", nested, token);

        // Assert
        Assert.Throws<InvalidDataException>(readBroken);
        Assert.Throws<InvalidDataException>(readNested);
    }

    /// <summary>Читает данные и исходную формулу без вычисления.</summary>
    [Fact]
    public void ReadsWorkbook()
    {
        // Arrange
        byte[] data = Package(("xl/workbook.xml", """
            <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
            <sheets><sheet name="Итого" sheetId="1" r:id="rId1"/></sheets></workbook>
            """), ("xl/_rels/workbook.xml.rels", """
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
            <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
            </Relationships>
            """), ("xl/worksheets/sheet1.xml", """
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
            <sheetData><row r="1"><c r="A1"><v>30</v></c><c r="B1"><f>A1*2</f><v>55</v></c></row></sheetData></worksheet>
            """));

        // Act
        FileReport report = FileInspector.Inspect("1.xlsx", data, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("XLSX", report.Format);
        Assert.False(Assert.Single(report.Parts).Truncated);
        Assert.Contains("[Лист Итого]", report.Text);
        // Сохранённое значение намеренно отличается от вычисленного.
        Assert.Contains("1: 30\t55", report.Text);
        Assert.Contains("sheet1.xml B1 = A1*2", report.Text);
        Assert.DoesNotContain("60", report.Text);
    }

    /// <summary>Путь из архива не используется для доступа к диску. Бинарная часть не выдаётся как текст.</summary>
    [Fact]
    public void ArchiveUsesNumbers()
    {
        // Arrange
        byte[] zip = Package(("../one.txt", "русский текст"), ("binary.bin", "\0\x01"), ("two.csv", "a,b"));

        // Act
        FileReport report = FileInspector.Inspect("1.zip", zip, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Zip", report.Format);
        Assert.Equal("one.txt", report.Parts[0].Name);
        Assert.Equal("русский текст", report.Read(0, 1));
        Assert.True(report.Parts[1].Truncated);
        Assert.Equal("a,b", report.Read(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Read(0, 4));
    }

    /// <summary>Отвергает запрещённые XML-объявления и переполнение лимита количества файлов.</summary>
    [Fact]
    public void RejectsUnsafeContainers()
    {
        // Arrange
        byte[] document = Package(("word/document.xml", """<!DOCTYPE p [<!ENTITY x "skip">]><p><t>&x;</t></p>"""));
        byte[] archive = Package(Enumerable.Range(1, 129).Select(i => ($"{i}.txt", "ok")).ToArray());

        // Act
        Action readDocument = () => FileInspector.Inspect("bad.docx", document, TestContext.Current.CancellationToken);
        Action readArchive = () => FileInspector.Inspect("bad.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(readDocument);
        Assert.Throws<InvalidDataException>(readArchive);
    }

    /// <summary>Извлекает кириллицу из RTF без служебных групп.</summary>
    [Fact]
    public void ReadsRichText()
    {
        // Arrange
        byte[] input = Encoding.ASCII.GetBytes(
            @"{\rtf1\ansi\ansicpg1251 {\fonttbl hidden}{\*\unknown skip}\'cf\'f0\u1080?\par " +
            @"{\uc2\u1071??}\u1072?\tab \{test\}{\pict\bin3 abc}\line end}");

        // Act
        FileReport report = FileInspector.Inspect("message.rtf", input, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("RTF", report.Format);
        Assert.Equal("При\nЯа\t{test}\nend", Assert.Single(report.Parts).Text);
    }

    /// <summary>Чтение, поиск и отмена для большого UTF-8 файла.</summary>
    [Fact]
    public void BoundsText()
    {
        // Arrange
        byte[] data = Encoding.UTF8.GetBytes(new string('a', 15000) + "найти" + new string('б', 500000));

        // Act
        FileReport report = FileInspector.Inspect("source.cs", data, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(Assert.Single(report.Parts).Truncated);
        Assert.Equal(FileReport.PAGE, report.Read(0).Length);
        Assert.Contains("найти", report.Search("найти", 0));
        Assert.Contains("найти", report.Read(14000));
        Assert.Throws<OperationCanceledException>(() => FileInspector.Inspect("1", data, new CancellationToken(true)));
    }
}
