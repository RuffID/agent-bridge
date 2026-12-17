using System.Buffers.Binary;
using System.Text;
using OpenMcdf;

namespace AgentBridge.Files;

/// <summary>Читает старые двоичные книги и основной текст Word 97–2003 из таблицы фрагментов MS-DOC.</summary>
internal static class LegacyOffice
{
    /// <summary>Выбирает обработчик по внутренним потокам OLE.</summary>
    internal static string Read(byte[] data, TextBuffer output, CancellationToken token)
    {
        using MemoryStream source = new(data, false);
        using RootStorage storage = RootStorage.Open(source);

        if (storage.ContainsEntry("Workbook") || storage.ContainsEntry("Book"))
        {
            OfficeReader.ReadTable(data, output, token);
            return "XLS";
        }

        using CfbStream document = storage.OpenStream("WordDocument");

        ReadOnlySpan<byte> word = Load(document, token);
        ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(word[10..]);
        if (word.Length < 426 || (flags & 0x8100) != 0 || BinaryPrimitives.ReadUInt16LittleEndian(word) != 0xa5ec)
        {
            throw new InvalidDataException();
        }

        string tableName = "0Table";
        if ((flags & 0x0200) != 0)
        {
            tableName = "1Table";
        }

        using CfbStream table = storage.OpenStream(tableName);

        // FibRgFcLcb97.fcClx / lcbClx, FibRgLw97.ccpText.
        ReadOnlySpan<byte> clx = Load(table, token).AsSpan(Number(word, 418), Number(word, 422));
        while (clx[0] == 1)
        {
            token.ThrowIfCancellationRequested();
            clx = clx[(3 + BinaryPrimitives.ReadUInt16LittleEndian(clx[1..]))..];
        }

        if (clx[0] != 2)
        {
            throw new InvalidDataException();
        }

        ReadOnlySpan<byte> pieces = clx.Slice(5, Number(clx, 1));
        int count = (pieces.Length - 4) / 12;
        int end = Number(word, 76);
        int page = 1252;
        if ((BinaryPrimitives.ReadUInt16LittleEndian(word[6..]) & 0x3ff) == 25)
        {
            page = 1251;
        }

        for (int i = 0; i < count && !output.Truncated; i++)
        {
            token.ThrowIfCancellationRequested();
            int start = Number(pieces, i * 4);
            if (start >= end)
            {
                break;
            }

            int length = Math.Min(end, Number(pieces, 4 * (i + 1))) - start;
            int offset = Number(pieces, 4 * (count + 1) + i * 8 + 2);
            string text;
            if ((offset & 0x40000000) != 0)
            {
                text = Encoding.GetEncoding(page).GetString(word.Slice((offset & 0x3fffffff) / 2, length));
            }
            else
            {
                text = Encoding.Unicode.GetString(word.Slice(offset, checked(length * 2)));
            }

            output.Add(text.Replace('\r', '\n').Replace('\a', '\t'));
        }

        return "DOC";
    }

    /// <summary>Читает целое число из таблицы Word.</summary>
    private static int Number(ReadOnlySpan<byte> data, int index)
    {
        return BinaryPrimitives.ReadInt32LittleEndian(data[index..]);
    }

    /// <summary>Ограничивает чтение внутренних потоков.</summary>
    private static byte[] Load(CfbStream stream, CancellationToken token)
    {
        if (stream.Length > FileInspector.MAX_BYTES)
        {
            throw new InvalidDataException();
        }

        return Containers.ReadBytes(stream, stream.Length, token);
    }
}
