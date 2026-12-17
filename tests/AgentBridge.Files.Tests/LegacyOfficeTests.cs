using System.Buffers.Binary;
using System.Text;
using OpenMcdf;
using Xunit;

namespace AgentBridge.Files.Tests;

/// <summary>Проверяет чтение потоков старых форматов Office в настоящем контейнере OLE.</summary>
public class LegacyOfficeTests
{
    /// <summary>Обе таблицы Word связывают однобайтовый и Unicode-фрагменты только основной истории.</summary>
    [Theory]
    [InlineData(0, "0Table")]
    [InlineData(0x0200, "1Table")]
    public void ReadsWordPieces(int flags, string table)
    {
        // Arrange
        byte[] file = WordDocument(flags, table);

        // Act
        FileReport report = FileInspector.Inspect("book.xls", file, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("DOC", report.Format);
        Assert.Equal(new FilePart("book.xls", "DOC", "Цена\t42\nИтого Ω"), Assert.Single(report.Parts));
    }

    /// <summary>Устанавливает признаки шифрования и обфускации на читаемом образце без настоящих секретов.</summary>
    [Theory]
    [InlineData(0x0100)]
    [InlineData(0x8100)]
    public void RejectsProtectedWord(int flags)
    {
        // Arrange
        byte[] file = WordDocument(flags, "0Table");

        // Act
        Action inspect = () => FileInspector.Inspect("locked.doc", file, TestContext.Current.CancellationToken);

        // Assert
        Assert.Throws<InvalidDataException>(inspect);
    }

    /// <summary>Проверяет имя листа BIFF8, непустые ячейки по обе стороны пропуска и десятичную точку.</summary>
    [Fact]
    public void ReadsBinaryWorkbook()
    {
        // Arrange
        byte[] file = CompoundFile(("Workbook", Workbook()));

        // Act
        FileReport report = FileInspector.Inspect("record.doc", file, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("XLS", report.Format);
        Assert.Equal(new FilePart("record.doc", "XLS", "[Лист Счёт]\n1: Чай\t\t12.5"), Assert.Single(report.Parts));
    }

    /// <summary>Создаёт минимальный FIB Word 97 и таблицу CLX с разными способами хранения текста.</summary>
    private static byte[] WordDocument(int flags, string table)
    {
        const int TEXT_OFFSET = 1024;
        const string BODY = "42\rИтого Ω\r";
        const string FOOTNOTE = "скрыто";
        byte[] word = new byte[2048];
        byte[] price = [0xD6, 0xE5, 0xED, 0xE0, 7]; // «Цена» в Windows-1251 и конец ячейки.
        int unicodeOffset = TEXT_OFFSET + price.Length + 1;
        int bodyLength = price.Length + BODY.Length;

        BinaryPrimitives.WriteUInt16LittleEndian(word, 0xA5EC);
        BinaryPrimitives.WriteUInt16LittleEndian(word.AsSpan(2), 0x00C1);
        BinaryPrimitives.WriteUInt16LittleEndian(word.AsSpan(6), 0x0419);
        BinaryPrimitives.WriteUInt16LittleEndian(word.AsSpan(10), (ushort)flags);
        BinaryPrimitives.WriteInt32LittleEndian(word.AsSpan(24), TEXT_OFFSET);
        BinaryPrimitives.WriteInt32LittleEndian(word.AsSpan(76), bodyLength);
        price.CopyTo(word, TEXT_OFFSET);
        Encoding.Unicode.GetBytes(BODY + FOOTNOTE, word.AsSpan(unicodeOffset));

        // PlcPcd содержит три позиции символов и два восьмибайтовых описателя фрагментов.
        using MemoryStream clx = new();
        using BinaryWriter writer = new(clx);

        writer.Write((byte)2);
        writer.Write(28);
        writer.Write(0);
        writer.Write(price.Length);
        writer.Write(bodyLength + FOOTNOTE.Length);
        writer.Write((ushort)0);
        writer.Write(0x40000000 | (TEXT_OFFSET * 2));
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        writer.Write(unicodeOffset);
        writer.Write((ushort)0);

        BinaryPrimitives.WriteInt32LittleEndian(word.AsSpan(422), (int)clx.Length);

        return CompoundFile(("WordDocument", word), (table, clx.ToArray()));
    }

    /// <summary>Формирует глобальные записи BIFF8 и лист с текстовой и числовой ячейками.</summary>
    private static byte[] Workbook()
    {
        using MemoryStream data = new();
        using BinaryWriter writer = new(data);

        WriteBof(writer, 0x0005);
        writer.Write((ushort)0x0085); // BOUNDSHEET
        writer.Write((ushort)16);
        long address = data.Position;
        writer.Write(0);
        writer.Write((ushort)0);
        writer.Write((byte)4);
        writer.Write((byte)1);
        writer.Write(Encoding.Unicode.GetBytes("Счёт"));
        writer.Write(0x0000000A); // EOF

        int sheetOffset = (int)data.Position;
        data.Position = address;
        writer.Write(sheetOffset);
        data.Position = sheetOffset;

        WriteBof(writer, 0x0010);
        writer.Write((ushort)0x0204); // LABEL A1
        writer.Write((ushort)15);
        writer.Write(new byte[6]);
        writer.Write((ushort)3);
        writer.Write((byte)1);
        writer.Write(Encoding.Unicode.GetBytes("Чай"));

        writer.Write((ushort)0x0203); // NUMBER C1
        writer.Write((ushort)14);
        writer.Write((ushort)0);
        writer.Write((ushort)2);
        writer.Write((ushort)0);
        writer.Write(12.5);
        writer.Write(0x0000000A);

        return data.ToArray();
    }

    /// <summary>Начинает поток книги или листа BIFF8.</summary>
    private static void WriteBof(BinaryWriter writer, ushort kind)
    {
        writer.Write((ushort)0x0809);
        writer.Write((ushort)16);
        writer.Write((ushort)0x0600);
        writer.Write(kind);
        writer.Write(new byte[12]);
    }

    /// <summary>Упаковывает потоки OLE без файлов на диске.</summary>
    private static byte[] CompoundFile(params (string Name, byte[] Content)[] streams)
    {
        using MemoryStream file = new();

        using (RootStorage storage = RootStorage.Create(file))
        {
            foreach ((string name, byte[] content) in streams)
            {
                using CfbStream stream = storage.CreateStream(name);

                stream.Write(content);
            }
        }

        return file.ToArray();
    }
}
