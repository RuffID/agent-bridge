using System.Text;
using Xunit;

namespace AgentBridge.Files.Tests;

/// <summary>Проверяет распознавание текста, единицы смещения и границы результатов чтения.</summary>
public class TextReportTests
{
    /// <summary>Проверяет обе последовательности байтов UTF-16 и UTF-32 и удаление BOM UTF-8.</summary>
    [Theory]
    [InlineData(65001)]
    [InlineData(1200)]
    [InlineData(1201)]
    [InlineData(12000)]
    [InlineData(12001)]
    public void ReadsUnicodeWithPreamble(int codePage)
    {
        // Arrange
        const string TEXT = "Ёж 🦔\r\nСумма\t15";
        Encoding encoding = Encoding.GetEncoding(codePage);
        byte[] bytes = [.. encoding.GetPreamble(), .. encoding.GetBytes(TEXT)];

        // Act
        FileReport report = FileInspector.Inspect(@"dir/one\таблица.pdf", bytes, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("таблица.pdf", report.Name);
        Assert.Equal("text", report.Format);
        Assert.Equal(new FilePart(report.Name, "text", TEXT), Assert.Single(report.Parts));
        Assert.Equal("[1] таблица.pdf (text)\n" + TEXT, report.Text);
    }

    /// <summary>Читает байты Windows-1251 без предварительной регистрации кодировки в тесте.</summary>
    [Fact]
    public void ReadsCyrillicCsv()
    {
        // Arrange
        byte[] bytes = [0xCF, 0xF0, 0xE8, 0xE2, 0xE5, 0xF2, 0x3B, 0x31, 0x35];

        // Act
        FileReport report = FileInspector.Inspect("data.csv", bytes, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Привет;15", report.Read(0, 1));
        Assert.False(Assert.Single(report.Parts).Truncated);
    }

    /// <summary>Следующее чтение начинается по фактической длине фрагмента перед парой UTF-16.</summary>
    [Fact]
    public void ContinuesBeforeSurrogatePair()
    {
        // Arrange
        string prefix = new('я', 11999);
        string body = prefix + "😀конец";
        FileReport report = FileInspector.Inspect("text", Encoding.UTF8.GetBytes(body), TestContext.Current.CancellationToken);

        // Act
        string first = report.Read(0, 1);
        string next = report.Read(first.Length, 1);

        // Assert
        Assert.Equal(prefix, first);
        Assert.Equal("😀конец", next);
        Assert.Equal(body, first + next);
        Assert.Empty(report.Read(body.Length, 1));
        Assert.Empty(report.Read(report.Text.Length));
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Read(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Read(report.Text.Length + 1));
    }

    /// <summary>Смещение поиска относится к общему тексту с заголовком, включая два символа UTF-16 у эмодзи.</summary>
    [Fact]
    public void SearchesFromInclusivePosition()
    {
        // Arrange
        const string HEADER = "[1] a (text)\n";
        string gap = new('x', 500);
        string prefix = "до.ход😀" + gap;
        byte[] data = Encoding.UTF8.GetBytes(prefix + "До.Ход" + gap + "доХход");
        FileReport report = FileInspector.Inspect("a", data, TestContext.Current.CancellationToken);
        int position = HEADER.Length + prefix.Length;

        // Act
        string fromFirst = report.Search("ДО.ХОД", HEADER.Length);
        string fromSecond = report.Search("ДО.ХОД", position);
        string afterSecond = report.Search("ДО.ХОД", position + 1);

        // Assert
        Assert.StartsWith($"{HEADER.Length}: ", fromFirst);
        Assert.Contains($"{position}: ", fromFirst);
        Assert.StartsWith($"{position}: ", fromSecond);
        Assert.Contains("До.Ход", fromSecond);
        Assert.DoesNotContain("до.ход😀", fromSecond);
        Assert.Empty(afterSecond);
        Assert.Empty(report.Search("ход", report.Text.Length));
    }

    /// <summary>Проверяет пригодность контекста поиска для строгого кодирования при эмодзи на обеих границах.</summary>
    [Fact]
    public void KeepsSearchContextValidUnicode()
    {
        // Arrange
        string text = "😀" + new string('a', 179) + "цель" + new string('b', 239) + "😀";
        FileReport report = FileInspector.Inspect("a", Encoding.UTF8.GetBytes(text), TestContext.Current.CancellationToken);
        UTF8Encoding strict = new(false, true);

        // Act
        string context = report.Search("цель", 0);

        // Assert
        Assert.Contains("цель", context);
        Assert.Equal(context, strict.GetString(strict.GetBytes(context)));
    }

    /// <summary>Проверяет длину запроса и ограничение подборки при множестве совпадений.</summary>
    [Fact]
    public void BoundsQueriesAndResults()
    {
        // Arrange
        string query = new('a', 256);
        byte[] data = Encoding.UTF8.GetBytes(new string('a', 30000));
        FileReport report = FileInspector.Inspect("a.txt", data, TestContext.Current.CancellationToken);

        // Act
        string matches = report.Search(query, 0);

        // Assert
        Assert.Contains(query, matches);
        Assert.InRange(matches.Length, 1, 12000);
        Assert.Throws<ArgumentException>(() => report.Search(" \t", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Search(query + "a", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Search(query, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Search(query, report.Text.Length + 1));
    }

    /// <summary>Различает полный текст на границе лимита и фактически отброшенную пару UTF-16.</summary>
    [Theory]
    [InlineData(512000, "", false)]
    [InlineData(511999, "😀", true)]
    public void ReportsActualTextLoss(int length, string extra, bool truncated)
    {
        // Arrange
        string prefix = new('a', length);
        byte[] data = Encoding.UTF8.GetBytes(prefix + extra);

        // Act
        FileReport report = FileInspector.Inspect("a.txt", data, TestContext.Current.CancellationToken);

        // Assert
        FilePart part = Assert.Single(report.Parts);
        Assert.Equal(prefix, part.Text);
        Assert.Equal(truncated, part.Truncated);
    }

    /// <summary>Проверяет размер исходного массива независимо от ограничения выдаваемого текста.</summary>
    [Fact]
    public void EnforcesInputLimit()
    {
        // Arrange
        const int SIZE = 20 * 1024 * 1024;
        byte[] allowed = new byte[SIZE];
        Array.Fill(allowed, (byte)'x');
        byte[] oversized = new byte[SIZE + 1];
        Array.Fill(oversized, (byte)'x');
        CancellationToken token = TestContext.Current.CancellationToken;

        // Act
        FileReport report = FileInspector.Inspect("limit", allowed, token);
        Action inspect = () => FileInspector.Inspect("excess", oversized, token);

        // Assert
        FilePart part = Assert.Single(report.Parts);
        Assert.Equal(512000, part.Text.Length);
        Assert.True(part.Truncated);
        Assert.Throws<InvalidDataException>(inspect);
    }
}
