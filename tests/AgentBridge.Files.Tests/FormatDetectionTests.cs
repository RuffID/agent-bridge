using System.Text;
using Xunit;

namespace AgentBridge.Files.Tests;

/// <summary>Проверяет границы распознавания содержимого без доверия к расширению.</summary>
public class FormatDetectionTests
{
    /// <summary>Распознаёт полную сигнатуру и отвергает ту же сигнатуру без последнего байта.</summary>
    [Theory]
    [InlineData("FFD8FF", "image/jpeg")]
    [InlineData("89504E470D0A1A0A", "image/png")]
    [InlineData("474946383761", "image/gif")]
    [InlineData("474946383961", "image/gif")]
    [InlineData("524946462400000057454250", "image/webp")]
    public void RequiresFullImageSignature(string hex, string mime)
    {
        // Arrange
        byte[] signature = Convert.FromHexString(hex);

        // Act
        string? complete = FileInspector.ImageMime(signature);
        string? partial = FileInspector.ImageMime(signature.AsSpan(0, signature.Length - 1));

        // Assert
        Assert.Equal(mime, complete);
        Assert.Null(partial);
    }

    /// <summary>Не принимает за WebP произвольный RIFF или другое семейство контейнеров с меткой WEBP.</summary>
    [Fact]
    public void RequiresBothWebpMarkers()
    {
        // Arrange
        ReadOnlySpan<byte> wave = "RIFF....WAVE"u8;
        ReadOnlySpan<byte> other = "FORM....WEBP"u8;

        // Act
        string? audio = FileInspector.ImageMime(wave);
        string? unknown = FileInspector.ImageMime(other);

        // Assert
        Assert.Null(audio);
        Assert.Null(unknown);
    }

    /// <summary>Отвергает пустые данные, управляющие байты и оборванные заголовки известных форматов.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("200A0920")]
    [InlineData("00010203")]
    [InlineData("808182")]
    [InlineData("255044462D312E37")]
    [InlineData("504B0304")]
    [InlineData("526172211A0700")]
    [InlineData("377ABCAF271C")]
    [InlineData("D0CF11E0A1B11AE1")]
    public void RejectsUnreadableFile(string hex)
    {
        // Arrange
        byte[] bytes = Convert.FromHexString(hex);

        // Act
        Action inspect = () => FileInspector.Inspect("file.txt", bytes, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Проверяет повреждённые управляющие слова и нарушение структуры RTF после видимого текста.</summary>
    [Theory]
    [InlineData(@"{\rtf1 start\bin50 abc}")]
    [InlineData(@"{\rtf1 start\'xy}")]
    [InlineData(@"{\rtf1 start}}")]
    [InlineData(@"{\rtf1 start{\b missing end")]
    public void RejectsDamagedRichText(string raw)
    {
        // Arrange
        byte[] bytes = Encoding.ASCII.GetBytes(raw);

        // Act
        Action inspect = () => FileInspector.Inspect("file.rtf", bytes, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Проверяет знаковые коды UTF-16 в RTF и игнорирование физических переносов строки.</summary>
    [Fact]
    public void ReadsSignedUnicodeInRichText()
    {
        // Arrange
        byte[] data = "{\\rtf1\\ansi\\uc1 start\r\n\\u-10179?\\u-8704?\\par end}"u8.ToArray();

        // Act
        FileReport report = FileInspector.Inspect("unicode.txt", data, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new FilePart("unicode.txt", "RTF", "start😀\nend"), Assert.Single(report.Parts));
    }

    /// <summary>Отказывает при превышении разрешённой глубины групп RTF.</summary>
    [Fact]
    public void RejectsExcessiveRtfNesting()
    {
        // Arrange
        string raw = @"{\rtf1 " + new string('{', 128) + "text" + new string('}', 129);
        byte[] data = Encoding.ASCII.GetBytes(raw);

        // Act
        Action inspect = () => FileInspector.Inspect("deep.rtf", data, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Исключает путь и управляющие символы, ограничивает длину имени, заменяет пустое имя.</summary>
    [Fact]
    public void SanitizesDisplayName()
    {
        // Arrange
        string label = new('я', 128);
        string name = "../dir\\\r\n" + label + ".jpg";
        byte[] text = "plain"u8.ToArray();
        CancellationToken token = TestContext.Current.CancellationToken;

        // Act
        FileReport named = FileInspector.Inspect(name, text, token);
        FileReport unnamed = FileInspector.Inspect("dir/   ", text, token);

        // Assert
        Assert.Equal(label, named.Name);
        Assert.Equal($"[1] {label} (text)\nplain", named.Text);
        Assert.Equal("file", unnamed.Name);
        Assert.Equal("plain", unnamed.Read(0, 1));
    }
}
