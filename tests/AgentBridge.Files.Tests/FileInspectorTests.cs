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
            <w:document xmlns:w="urn:test"><w:body><w:p><w:r><w:t>Договор</w:t></w:r></w:p>
            <w:tbl><w:tr><w:tc><w:p><w:r><w:t>Оплата до 15 мая</w:t></w:r></w:p></w:tc></w:tr></w:tbl>
            </w:body></w:document>
            """));

        // Act
        FileReport report = FileInspector.Inspect("1.bin", file, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("DOCX", report.Format);
        Assert.Contains("Договор", report.Text);
        Assert.Contains("15 мая", report.Search("ОПЛАТА", 0));
    }

    /// <summary>Разделяет слайды и упорядочивает их по номерам.</summary>
    [Fact]
    public void ReadsPowerPoint()
    {
        // Arrange
        byte[] data = Package(("ppt/presentation.xml", "<p/>"),
            ("ppt/slides/slide10.xml", "<s><t>Last</t></s>"), ("ppt/slides/slide2.xml", "<s><t>First</t></s>"));

        // Act
        FileReport report = FileInspector.Inspect("1.pptx", data, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("PPTX", report.Format);
        Assert.True(report.Text.IndexOf("First", StringComparison.Ordinal) < report.Text.IndexOf("Last", StringComparison.Ordinal));
    }

    /// <summary>Проверяет текстовую страницу PDF без внешних шрифтов.</summary>
    [Fact]
    public void ReadsPdf()
    {
        // Arrange
        using PdfDocumentBuilder builder = new();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(250, 300).AddText("Example", 14, new PdfPoint(20, 200), font);

        // Act
        FileReport report = FileInspector.Inspect("test.pdf", builder.Build(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("PDF", report.Format);
        Assert.Contains("Example", report.Text);
    }

    /// <summary>Для страниц без текста извлекает до трёх встроенных изображений.</summary>
    [Fact]
    public void ReadsScannedPagesWithinBudget()
    {
        // Arrange
        using PdfDocumentBuilder builder = new();
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        for (int i = 0; i < 4; i++)
        {
            builder.AddPage(250, 300).AddPng(png, new PdfRectangle(0, 0, 250, 300));
        }

        List<int> pages = [];

        // Act
        FileReport report = FileInspector.Inspect("scan.pdf", builder.Build(), TestContext.Current.CancellationToken,
            (page, mime, bytes) =>
            {
                Assert.Equal("image/png", mime);
                Assert.Equal(mime, FileInspector.ImageMime(bytes));
                pages.Add(page);
            });

        // Assert
        Assert.Equal([1, 2, 3], pages);
        Assert.True(Assert.Single(report.Parts).Truncated);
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
            <sheetData><row r="1"><c r="A1"><v>30</v></c><c r="B1"><f>A1*2</f><v>60</v></c></row></sheetData></worksheet>
            """));

        // Act
        FileReport report = FileInspector.Inspect("1.xlsx", data, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("Итого", report.Text);
        Assert.Contains("30\t60", report.Text);
        Assert.Contains("B1 = A1*2", report.Text);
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
        byte[] input = Encoding.ASCII.GetBytes(@"{\rtf1\ansi\ansicpg1251 {\fonttbl hidden}\'cf\'f0\u1080?\par test}");

        // Act
        FileReport report = FileInspector.Inspect("message.rtf", input, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("При", report.Text);
        Assert.DoesNotContain("hidden", report.Text);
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
