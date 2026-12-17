using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Xunit;

namespace AgentBridge.Files.Tests;

/// <summary>Проверяет полученные байты повторным открытием, включая исходный документ.</summary>
public class FileComposerTests
{
    /// <summary>Замена между фрагментами Word сохраняет разметку и исходный пакет.</summary>
    [Fact]
    public void EditsAcrossWordRuns()
    {
        // Arrange
        FileArtifact document = FileComposer.Create("Договор.docx", "Цена 100 рублей\nПодпись", token: TestContext.Current.CancellationToken);
        using MemoryStream data = new();
        data.Write(document.Bytes);
        using (ZipArchive archive = new(data, ZipArchiveMode.Update, true))
        {
            ZipArchiveEntry entry = archive.GetEntry("word/document.xml")!;
            using Stream xml = entry.Open();
            XElement root = XElement.Load(xml);
            XNamespace w = root.Name.Namespace;
            XElement run = root.Descendants(w + "r").First();
            run.Element(w + "t")!.Value = "Цена 1";
            run.AddAfterSelf(new XElement(w + "r", new XElement(w + "rPr", new XElement(w + "b")), new XElement(w + "t", "00 рублей")));
            xml.SetLength(0);
            root.Save(xml);
        }

        FileArtifact original = new(document.Name, data.ToArray());

        // Act
        FileArtifact result = FileComposer.Edit(original, [new("100", "250")], token: TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("Цена 100 рублей", Read(original));
        Assert.Contains("Цена 250 рублей", Read(result));
        Assert.Contains("Подпись", Read(result));
        using ZipArchive output = new(new MemoryStream(result.Bytes));
        using Stream documentXml = output.GetEntry("word/document.xml")!.Open();
        Assert.Contains(XElement.Load(documentXml).Descendants(), e => e.Name.LocalName == "b");
    }

    /// <summary>Формулы записываются с корректной адресацией строк.</summary>
    [Fact]
    public void AddsColumnWithFormulas()
    {
        // Arrange
        FileArtifact source = FileComposer.Create("таблица.xlsx", "Цена\tШт\n100\t2\n200\t3", token: TestContext.Current.CancellationToken);

        // Act
        FileArtifact result = FileComposer.Edit(source, [new("Лист1!C1", "Итого"), new("Лист1!C2:C3", "=A{row}*B{row}")], token: TestContext.Current.CancellationToken);

        // Assert
        string text = Read(result);
        Assert.Contains("Итого", text);
        Assert.Contains("A2*B2", text);
        Assert.Contains("A3*B3", text);
        Assert.Contains("100", text);
        Assert.DoesNotContain("Итого", Read(source));
    }

    /// <summary>Сценарий экспорта русского текста в многостраничный PDF.</summary>
    [Fact]
    public void ExportsRussianPdf()
    {
        // Arrange
        string path = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf")
            : "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf";
        byte[] font = File.ReadAllBytes(path);
        FileArtifact source = FileComposer.Create("цена.docx", "Итого 250 рублей\n" + new string('\n', 55) + "Конец", token: TestContext.Current.CancellationToken);
        FileReport report = FileInspector.Inspect(source.Name, source.Bytes, token: TestContext.Current.CancellationToken);

        // Act
        FileArtifact result = FileComposer.ConvertText(report, "цена.pdf", font, token: TestContext.Current.CancellationToken);

        // Assert
        string text = Read(result);
        Assert.Contains("Итого 250 рублей", text);
        Assert.Contains("Страница 2", text);
        Assert.Contains("Конец", text);
    }

    /// <summary>Изменения не затрагивают переносы строк или BOM.</summary>
    [Fact]
    public void EditsSourceText()
    {
        // Arrange
        FileArtifact original = new("code.py", [.. Encoding.UTF8.Preamble, .. "  foo\r\nbar\r\n"u8]);

        // Act
        FileArtifact result = FileComposer.Edit(original, [new("foo", "тест")], token: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("\uFEFF  тест\r\nbar\r\n", Encoding.UTF8.GetString(result.Bytes));
    }

    /// <summary>Экспорт чужого TSV не превращает значения в активные формулы.</summary>
    [Fact]
    public void TabularInputPreservesLiteralFormula()
    {
        // Arrange
        CancellationToken ct = TestContext.Current.CancellationToken;
        FileReport report = FileInspector.Inspect("table.tsv", "value\t=1+2"u8.ToArray(), ct);

        // Act
        FileArtifact file = FileComposer.ConvertText(report, "table.xlsx", token: ct);

        // Assert
        using ZipArchive output = new(new MemoryStream(file.Bytes));
        using Stream sheet = output.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        XElement root = XElement.Load(sheet);
        Assert.Empty(root.Descendants(root.Name.Namespace + "f"));
        Assert.Contains("=1+2", Read(file));
    }

    /// <summary>Опасные адреса, формулы и имена не допускаются.</summary>
    [Theory]
    [InlineData("D1", "=WEBSERVICE(A1)")]
    [InlineData("D1", "=cmd|'x'!A1")]
    [InlineData("Other!D1", "Text")]
    [InlineData("A1:A5001", "Text")]
    public void RejectsUnsupportedExcelChanges(string address, string value)
    {
        // Arrange
        FileArtifact source = FileComposer.Create("sheet.xlsx", "cell", token: TestContext.Current.CancellationToken);

        // Act
        Exception? error = Record.Exception(() => FileComposer.Edit(source, [new(address, value)], token: TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidDataException>(error);
    }

    /// <summary>При неоднозначной правке результат не выдаётся.</summary>
    [Theory]
    [InlineData("docx")]
    [InlineData("txt")]
    public void RejectsAmbiguousChanges(string extension)
    {
        // Arrange
        FileArtifact source = FileComposer.Create("source." + extension, "abc abc", token: TestContext.Current.CancellationToken);

        // Act
        Exception? error = Record.Exception(() => FileComposer.Edit(source, [new("abc", "def")], token: TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidDataException>(error);
        Assert.Throws<InvalidDataException>(() => FileComposer.Create("../result.txt", "text", token: TestContext.Current.CancellationToken));
    }

    private static string Read(FileArtifact file)
    {
        return FileInspector.Inspect(file.Name, file.Bytes).Parts.Single().Text;
    }
}
