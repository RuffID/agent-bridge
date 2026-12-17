using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Xunit;

namespace AgentBridge.Files.Tests;

/// <summary>Проверяет доступ к записям архивов и ограничения распаковки через публичный API.</summary>
public class ArchiveTests
{
    // Собственные минимальные архивы с одним note.txt («Мир» в UTF-8).
    // RAR 4 без сжатия, 7z с методом Copy, ZIP с традиционным шифрованием и паролем test.
    private const string RAR =
        "526172211A0700CF907300000D00000000000000690274008028000600000006" +
        "00000002D216882F0000215014300800200000006E6F74652E747874D09CD0B8" +
        "D180C43D7B00400700";
    private const string SEVEN_ZIP =
        "377ABCAF271C0004652BB56106000000000000003400000000000000E91F586D" +
        "D09CD0B8D1800104060001090600070B01000101000C060A01D216882F000800" +
        "0005011113006E006F00740065002E0074007800740000000000";
    private const string PROTECTED_ZIP =
        "504B030414000100000000002150D216882F1200000006000000080000006E6F" +
        "74652E747874DFDF8A8CBDB0FB9C1ADDBA42CE6CC02756DF504B010214001400" +
        "0100000000002150D216882F1200000006000000080000000000000000000000" +
        "0000000000006E6F74652E747874504B05060000000001000100360000003800" +
        "00000000";
    private const int MIB = 1024 * 1024;

    /// <summary>Проверяет распаковку RAR и последовательное чтение 7z независимо от расширения.</summary>
    [Theory]
    [InlineData(RAR, "Rar")]
    [InlineData(SEVEN_ZIP, "SevenZip")]
    public void ReadsArchive(string hex, string format)
    {
        // Arrange
        byte[] file = Convert.FromHexString(hex);

        // Act
        FileReport report = FileInspector.Inspect("data.zip", file, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(format, report.Format);
        Assert.Equal(new FilePart("note.txt", "text", "Мир"), Assert.Single(report.Parts));
        Assert.Equal("Мир", report.Read(0, 1));
    }

    /// <summary>Защищённый ZIP не выдаётся как доступный архив с пустой частью.</summary>
    [Fact]
    public void RejectsEncryptedArchive()
    {
        // Arrange
        byte[] bytes = Convert.FromHexString(PROTECTED_ZIP);

        // Act
        Action inspect = () => FileInspector.Inspect("locked.zip", bytes, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Каталоги пропускаются, остальные записи сохраняют номера даже при одинаковых именах и отказах.</summary>
    [Fact]
    public void PreservesNumbersWithoutRecursing()
    {
        // Arrange
        byte[] nested = Zip(("secret.txt", "nested"u8.ToArray()));
        byte[] word = Zip(("word/document.xml", Encoding.UTF8.GetBytes("<p><t>Таблица</t></p>")));
        byte[] file = Zip(("dir/", []), ("dir/a.txt", "first"u8.ToArray()), ("other/a.txt", "second"u8.ToArray()),
            ("inner.zip", nested), ("inner.rar", Convert.FromHexString(RAR)), ("inner.7z", Convert.FromHexString(SEVEN_ZIP)),
            ("empty.txt", []), ("broken.pdf", "%PDF-1.6"u8.ToArray()), ("table.bin", word));

        // Act
        FileReport report = FileInspector.Inspect("archive.docx", file, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Zip", report.Format);
        Assert.Equal(8, report.Parts.Count);
        Assert.StartsWith("[1] a.txt (text)\nfirst\n\n[2] a.txt (text)\nsecond", report.Read(0));
        Assert.Equal("cond", report.Read(2, 2));
        Assert.DoesNotContain("nested", report.Text);
        Assert.DoesNotContain("Мир", report.Text);

        for (int entry = 3; entry <= 7; entry++)
        {
            Assert.True(report.Parts[entry - 1].Truncated);
            Assert.Empty(report.Read(0, entry));
        }

        Assert.Equal(new FilePart("table.bin", "DOCX", "Таблица"), report.Parts[7]);
        Assert.Equal("Таблица", report.Read(0, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Read(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Read(6, 1));
    }

    /// <summary>Проверяет независимые границы числа файлов ZIP и служебных частей DOCX.</summary>
    [Fact]
    public void AcceptsLastAllowedEntries()
    {
        // Arrange
        byte[] archive = Zip(Enumerable.Range(1, 128).Select(i => ($"{i}.txt", Encoding.UTF8.GetBytes($"n{i}"))).ToArray());
        byte[] word = OfficePackage(2048);
        byte[] oversized = OfficePackage(2049);
        CancellationToken token = TestContext.Current.CancellationToken;

        // Act
        FileReport files = FileInspector.Inspect("128.zip", archive, token);
        FileReport document = FileInspector.Inspect("2048.zip", word, token);
        Action inspect = () => FileInspector.Inspect("2049.zip", oversized, token);

        // Assert
        Assert.Equal(128, files.Parts.Count);
        Assert.Equal("n128", files.Read(0, 128));
        Assert.Equal(new FilePart("2048.zip", "DOCX", "body"), Assert.Single(document.Parts));
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Ограничивает отдельную запись, затем общий текст без заголовков, сохраняя недоступную запись.</summary>
    [Fact]
    public void LimitsIndividualAndCombinedText()
    {
        // Arrange
        byte[] large = Encoding.ASCII.GetBytes(new string('a', 128001));
        byte[] archive = Zip(("1", large), ("2", large), ("3", large), ("4", large), ("5", "tail"u8.ToArray()));

        // Act
        FileReport report = FileInspector.Inspect("many.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(5, report.Parts.Count);
        Assert.All(report.Parts, part => Assert.True(part.Truncated));
        Assert.All(report.Parts.Take(4), part => Assert.Equal(128000, part.Text.Length));
        Assert.Equal(512000, report.Parts.Sum(part => part.Text.Length));
        Assert.Empty(report.Read(0, 5));
        Assert.DoesNotContain("tail", report.Text);
    }

    /// <summary>Проверяет потерю одного символа в UTF-32 и Windows-1251 отдельно от длины результата.</summary>
    [Fact]
    public void DetectsExtraCharacterAcrossEncodings()
    {
        // Arrange
        string prefix = new('Я', 128000);
        byte[] utf32 = [.. Encoding.UTF32.GetPreamble(), .. Encoding.UTF32.GetBytes(prefix + "Я")];
        byte[] cyrillic = new byte[128001];
        Array.Fill(cyrillic, (byte)0xDF);
        byte[] archive = Zip(("exact", cyrillic[..128000]), ("ansi", cyrillic), ("utf32", utf32));

        // Act
        FileReport report = FileInspector.Inspect("encodings.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new FilePart("exact", "text", prefix), report.Parts[0]);
        Assert.Equal(new FilePart("ansi", "text", prefix, true), report.Parts[1]);
        Assert.Equal(new FilePart("utf32", "text", prefix, true), report.Parts[2]);
    }

    /// <summary>Отличает оборванный RTF от остановки внутри группы по лимиту записи.</summary>
    [Fact]
    public void DistinguishesRtfLimitFromDamage()
    {
        // Arrange
        string prefix = new('a', 128000);
        string group = @"{\rtf1 {\b " + prefix;
        byte[] archive = Zip(("exact.rtf", Encoding.ASCII.GetBytes(group + "}}")),
            ("long.rtf", Encoding.ASCII.GetBytes(group + "x}}")), ("broken.rtf", Encoding.ASCII.GetBytes(group)));

        // Act
        FileReport report = FileInspector.Inspect("groups.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new FilePart("exact.rtf", "RTF", prefix), report.Parts[0]);
        Assert.Equal(new FilePart("long.rtf", "RTF", prefix, true), report.Parts[1]);
        Assert.True(report.Parts[2].Truncated);
        Assert.Empty(report.Read(0, 3));
    }

    /// <summary>Вложенный ZIP с чужим пространством имён не подменяет документ OpenDocument.</summary>
    [Fact]
    public void DoesNotExtractUnrelatedNestedContentXml()
    {
        // Arrange
        byte[] inner = Zip(("content.xml", "<document-content xmlns='urn:catalog'>hidden</document-content>"u8.ToArray()));
        byte[] archive = Zip(("items.odt", inner), ("readme", "visible"u8.ToArray()));

        // Act
        FileReport report = FileInspector.Inspect("nested.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(report.Parts[0].Truncated);
        Assert.Empty(report.Read(0, 1));
        Assert.DoesNotContain("hidden", report.Text);
        Assert.Equal("visible", report.Read(0, 2));
    }

    /// <summary>Сравнивает пределы 20 и 48 МиБ с фактическим объёмом записей, а не размером ZIP.</summary>
    [Theory]
    [InlineData(20 * MIB + 1, 0, 0)]
    [InlineData(20 * MIB, 20 * MIB, 8 * MIB + 1)]
    public void RejectsExcessExpandedBytes(int first, int second, int third)
    {
        // Arrange
        byte[] archive = CompressedZip(first, second, third);

        // Act
        Action inspect = () => FileInspector.Inspect("limit.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Подтверждает включительность обоих пределов и чтение последней записи.</summary>
    [Fact]
    public void AcceptsExpandedLimit()
    {
        // Arrange
        byte[] archive = CompressedZip(20 * MIB, 20 * MIB, 8 * MIB);

        // Act
        FileReport report = FileInspector.Inspect("limit.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(3, report.Parts.Count);
        Assert.All(report.Parts, part => Assert.Equal(128000, part.Text.Length));
        Assert.Equal("aaa", report.Read(127997, 3));
    }

    /// <summary>Отдельно учитывает общий размер вложенных пакетов, даже когда внешний ZIP совсем мал.</summary>
    [Fact]
    public void ChecksCombinedNestedSize()
    {
        // Arrange
        byte[] inner = CompressedZip(16 * MIB + 1);
        byte[] allowed = Zip(("a.zip", inner), ("b.zip", inner));
        byte[] excess = Zip(("a.zip", inner), ("b.zip", inner), ("c.zip", inner));
        CancellationToken token = TestContext.Current.CancellationToken;

        // Act
        FileReport report = FileInspector.Inspect("pair.zip", allowed, token);
        Action inspect = () => FileInspector.Inspect("three.zip", excess, token);

        // Assert
        Assert.Equal(2, report.Parts.Count);
        Assert.All(report.Parts, part => Assert.True(part.Truncated));
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Отклоняет ZIP, в котором объявленная длина не совпадает с размером распакованного потока.</summary>
    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void VerifiesActualLength(int declaredLength)
    {
        // Arrange
        byte[] archive = Zip(("file.txt", "hello"u8.ToArray()));
        int directory = archive.AsSpan().LastIndexOf("PK\x01\x02"u8);
        Assert.True(directory > 0);

        // Согласованные ложные длины в локальном заголовке и центральном каталоге.
        BinaryPrimitives.WriteInt32LittleEndian(archive.AsSpan(22), declaredLength);
        BinaryPrimitives.WriteInt32LittleEndian(archive.AsSpan(directory + 24), declaredLength);

        // Act
        Action inspect = () => FileInspector.Inspect("wrong.zip", archive, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Создаёт компактные записи нужной длины из одного повторяемого блока.</summary>
    private static byte[] CompressedZip(params int[] sizes)
    {
        using MemoryStream data = new();

        byte[] block = new byte[65536];
        Array.Fill(block, (byte)'a');

        using (ZipArchive archive = new(data, ZipArchiveMode.Create, true))
        {
            for (int i = 0; i < sizes.Length; i++)
            {
                using Stream stream = archive.CreateEntry($"{i}.txt", CompressionLevel.Fastest).Open();

                for (int left = sizes[i]; left > 0; left -= block.Length)
                {
                    stream.Write(block, 0, Math.Min(left, block.Length));
                }
            }
        }

        return data.ToArray();
    }

    /// <summary>Помещает документ последней частью после пустых служебных записей.</summary>
    private static byte[] OfficePackage(int count)
    {
        return Zip([.. Enumerable.Range(1, count - 1).Select(i => ($"media/{i}", Array.Empty<byte>())),
            ("word/document.xml", "<p><t>body</t></p>"u8.ToArray())]);
    }

    /// <summary>Создаёт ZIP с произвольными двоичными записями в заданном порядке.</summary>
    private static byte[] Zip(params (string Name, byte[] Content)[] files)
    {
        using MemoryStream data = new();

        using (ZipArchive archive = new(data, ZipArchiveMode.Create, true))
        {
            foreach ((string name, byte[] content) in files)
            {
                using Stream stream = archive.CreateEntry(name).Open();

                stream.Write(content);
            }
        }

        return data.ToArray();
    }
}
