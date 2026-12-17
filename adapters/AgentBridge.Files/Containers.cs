using System.IO.Compression;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace AgentBridge.Files;

/// <summary>Читает контейнеры исключительно в памяти, не раскрывая архивы рекурсивно.</summary>
internal static class Containers
{
    private const int MAX_ENTRIES = 128;

    /// <summary>Определяет поддерживаемые архивы независимо от имени файла.</summary>
    internal static bool IsArchive(ReadOnlySpan<byte> data)
    {
        return data.StartsWith("PK\x03\x04"u8) || data.StartsWith("Rar!\x1a\x07"u8)
            || data.StartsWith((ReadOnlySpan<byte>)[0x37, 0x7a, 0xbc, 0xaf, 0x27, 0x1c]);
    }

    /// <summary>Проверяет число записей и суммарный объём до распаковки.</summary>
    internal static FileReport Read(string name, byte[] bytes, CancellationToken token)
    {
        using MemoryStream stream = new(bytes, false);
        if (bytes.AsSpan().StartsWith("PK"u8))
        {
            using ZipArchive zip = new(stream, ZipArchiveMode.Read, true);

            CheckZip(zip);
            if (OfficeReader.IsOffice(zip, token))
            {
                FilePart part = FileInspector.Extract(name, bytes, FileInspector.MAX_TEXT, token);
                return new FileReport(name, part.Format, [part]);
            }
        }

        stream.Position = 0;
        using IArchive archive = ArchiveFactory.OpenArchive(stream);
        long total = 0;
        int count = 0;
        foreach (IArchiveEntry entry in archive.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (++count > MAX_ENTRIES || entry.IsEncrypted || entry.LinkTarget is not null
                || entry.Size < 0 || entry.Size > FileInspector.MAX_BYTES || entry.Size > FileInspector.MAX_EXPANDED - total)
            {
                throw new InvalidDataException();
            }

            total += entry.Size;
        }

        List<FilePart> parts = [];
        int remaining = FileInspector.MAX_TEXT;
        long expanded = 0;
        long nested = 0;
        if (archive.IsSolid || archive.Type == ArchiveType.SevenZip)
        {
            using IReader reader = archive.ExtractAllEntries();

            while (reader.MoveToNextEntry())
            {
                token.ThrowIfCancellationRequested();
                if (!reader.Entry.IsDirectory)
                {
                    using Stream input = reader.OpenEntryStream();
                    AddPart(reader.Entry, input);
                }
            }
        }
        else
        {
            foreach (IArchiveEntry entry in archive.Entries)
            {
                token.ThrowIfCancellationRequested();
                if (!entry.IsDirectory)
                {
                    using Stream input = entry.OpenEntryStream();
                    AddPart(entry, input);
                }
            }
        }

        // Сверяем размер каждого потока с фактическим объёмом чтения и общим лимитом.
        void AddPart(IEntry entry, Stream input)
        {
            long size = entry.Size;
            if (parts.Count >= MAX_ENTRIES || size < 0 || size > FileInspector.MAX_BYTES || size > FileInspector.MAX_EXPANDED - expanded)
            {
                throw new InvalidDataException();
            }

            expanded += size;
            string label = FileInspector.Label(entry.Key ?? "file");
            byte[] data = ReadBytes(input, size, token);
            if (data.AsSpan().StartsWith("PK\x03\x04"u8))
            {
                using ZipArchive package = new(new MemoryStream(data, false));
                CheckZip(package);
                nested += package.Entries.Sum(item => item.Length);
                if (nested > FileInspector.MAX_EXPANDED)
                {
                    throw new InvalidDataException();
                }
            }

            FilePart part = ReadPart(label, data, Math.Min(remaining, 128000), token);
            parts.Add(part);
            remaining -= part.Text.Length;
        }

        if (parts.Count == 0)
        {
            throw new InvalidDataException();
        }

        return new FileReport(name, archive.Type.ToString(), parts);
    }

    /// <summary>Ограничивает распакованный размер каждого пакета Office и количество служебных записей.</summary>
    internal static void CheckZip(ZipArchive zip)
    {
        if (zip.Entries.Count > 2048)
        {
            throw new InvalidDataException();
        }

        long total = 0;
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (entry.Length < 0 || entry.Length > FileInspector.MAX_BYTES || entry.Length > FileInspector.MAX_EXPANDED - total)
            {
                throw new InvalidDataException();
            }

            total += entry.Length;
        }
    }

    /// <summary>Читает строго заявленную длину и проверяет конец потока.</summary>
    internal static byte[] ReadBytes(Stream source, long length, CancellationToken token)
    {
        byte[] data = new byte[checked((int)length)];
        for (int i = 0; i < data.Length; i += 65536)
        {
            token.ThrowIfCancellationRequested();
            source.ReadExactly(data.AsSpan(i, Math.Min(65536, data.Length - i)));
        }

        if (source.ReadByte() != -1)
        {
            throw new InvalidDataException();
        }

        return data;
    }

    /// <summary>Отмечает пропущенные части без подстановки бинарных данных в контекст модели.</summary>
    private static FilePart ReadPart(string label, byte[] bytes, int limit, CancellationToken token)
    {
        if (limit == 0)
        {
            return new FilePart(label, "лимит текста", "", true);
        }

        try
        {
            if (IsArchive(bytes) && !bytes.AsSpan().StartsWith("PK\x03\x04"u8))
            {
                throw new InvalidDataException();
            }

            return FileInspector.Extract(label, bytes, limit, token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            return new FilePart(label, "содержимое недоступно", "", true);
        }
    }
}
