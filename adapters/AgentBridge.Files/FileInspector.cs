using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AgentBridge.Files;

/// <summary>Определяет формат по содержимому. Читает данные без выполнения кода и обращения к внешним ресурсам.</summary>
public static class FileInspector
{
    /// <summary>Максимальный размер файла до распаковки.</summary>
    public const int MAX_BYTES = 20 * 1024 * 1024;
    internal const int MAX_TEXT = 512000;
    internal const int MAX_EXPANDED = 48 * 1024 * 1024;

    static FileInspector()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>Возвращает MIME поддерживаемой картинки по сигнатуре.</summary>
    public static string? ImageMime(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith((ReadOnlySpan<byte>)[137,80,78,71,13,10,26,10]))
        {
            return "image/png";
        }

        if (data.StartsWith((ReadOnlySpan<byte>)[0xff, 0xd8, 0xff]))
        {
            return "image/jpeg";
        }

        if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8))
        {
            return "image/gif";
        }

        if (data.Length >= 12 && data.StartsWith("RIFF"u8) && data[8..].StartsWith("WEBP"u8))
        {
            return "image/webp";
        }

        return null;
    }

    /// <summary>Разбирает содержимое. Для закрытых, неподдерживаемых или повреждённых документов возвращает безопасную ошибку.</summary>
    public static FileReport Inspect(string name, byte[] bytes, CancellationToken token = default,
        Action<int, string, byte[]>? receiveScan = null)
    {
        token.ThrowIfCancellationRequested();
        if (bytes.Length is 0 or > MAX_BYTES)
        {
            throw new InvalidDataException("Пустой файл или превышен лимит 20 МиБ.");
        }

        name = Label(name);
        try
        {
            if (Containers.IsArchive(bytes))
            {
                return Containers.Read(name, bytes, token);
            }

            FilePart part = Extract(name, bytes, MAX_TEXT, token, receiveScan);
            return new FileReport(name, part.Format, [part]);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new InvalidDataException("Не удалось прочитать файл. Проверьте формат, размер, наличие текста и защиту паролем.");
        }
    }

    /// <summary>Формирует короткую подпись, исключая управляющие символы и сегменты пути.</summary>
    internal static string Label(string name)
    {
        string label = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
        if (string.IsNullOrWhiteSpace(label))
        {
            return "file";
        }

        return new string(label.Where(c => !char.IsControl(c)).Take(128).ToArray());
    }

    /// <summary>Читает один файл после проверки контейнера.</summary>
    internal static FilePart Extract(string name, byte[] bytes, int limit, CancellationToken token,
        Action<int, string, byte[]>? receiveScan = null)
    {
        ReadOnlySpan<byte> data = bytes;
        TextBuffer text = new(limit, token);
        string format;
        bool incomplete = false;
        if (data.StartsWith("%PDF-"u8))
        {
            format = "PDF";
            using PdfDocument pdf = PdfDocument.Open(bytes, new ParsingOptions { MaxStackDepth = 128 });

            if (pdf.NumberOfPages > 500)
            {
                throw new InvalidDataException();
            }

            int scans = 0;
            int remaining = 8 * 1024 * 1024;
            for (int i = 1; i <= pdf.NumberOfPages; i++)
            {
                token.ThrowIfCancellationRequested();
                if (text.Length == limit)
                {
                    incomplete = true;
                    break;
                }

                Page current = pdf.GetPage(i);
                string page = ContentOrderTextExtractor.GetText(current);
                if (!string.IsNullOrWhiteSpace(page))
                {
                    text.Add($"\n[Страница {i}]\n");
                    text.Add(page);
                }
                else if (receiveScan is not null && scans < 3 && TryScan(current, remaining, out byte[] scan))
                {
                    receiveScan(i, ImageMime(scan)!, scan);
                    remaining -= scan.Length;
                    scans++;
                    text.Add($"\n[Страница {i}, вложенное изображение {scans}]\n");
                }
                else
                {
                    incomplete = true;
                }
            }
        }
        else if (data.StartsWith("PK\x03\x04"u8))
        {
            format = OfficeReader.Read(bytes, text, token);
        }
        else if (data.StartsWith((ReadOnlySpan<byte>)[0xd0, 0xcf, 0x11, 0xe0, 0xa1, 0xb1, 0x1a, 0xe1]))
        {
            format = LegacyOffice.Read(bytes, text, token);
        }
        else if (data.StartsWith("{\\rtf"u8))
        {
            format = "RTF";
            RichText.Read(bytes, text, token);
        }
        else
        {
            format = "text";
            text.Add(DecodeText(data, limit));
        }

        string content = text.Finish();
        if (content.Length == 0)
        {
            throw new InvalidDataException();
        }

        return new FilePart(name, format, content, text.Truncated || incomplete);
    }

    /// <summary>Берёт одиночное встроенное изображение страницы без текста. Векторную графику не растрирует.</summary>
    private static bool TryScan(Page page, int remaining, out byte[] result)
    {
        result = [];
        if (page.NumberOfImages != 1 || remaining <= 0)
        {
            return false;
        }

        IPdfImage image = page.GetImages().Single();
        if (image.WidthInSamples <= 0 || image.HeightInSamples <= 0
            || (long)image.WidthInSamples * image.HeightInSamples > 10000000 || image.RawBytes.Length > remaining)
        {
            return false;
        }

        if (ImageMime(image.RawBytes) is "image/jpeg" or "image/png")
        {
            result = image.RawBytes.ToArray();
            return true;
        }

        if (image.TryGetPng(out byte[]? png) && png.Length <= remaining)
        {
            result = png;
            return true;
        }

        return false;
    }

    /// <summary>Читает UTF с BOM, строгий UTF-8 и кириллический текст Windows-1251, отсеивая бинарные данные.</summary>
    private static string DecodeText(ReadOnlySpan<byte> data, int limit)
    {
        Encoding encoding = new UTF8Encoding(false, true);
        foreach (Encoding candidate in new[] { Encoding.UTF32, new UTF32Encoding(true, true), Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF8 })
        {
            if (data.StartsWith(candidate.Preamble))
            {
                encoding = candidate;
                data = data[candidate.Preamble.Length..];
                break;
            }
        }

        string value;
        int length = Math.Min(data.Length, (limit + 1) * 4);
        try
        {
            // За точной границей может оказаться ещё один символ из двух единиц UTF-16.
            char[] chars = new char[Math.Min(length, limit) + 2];
            encoding.GetDecoder().Convert(data[..length], chars, length == data.Length, out _, out int count, out _);
            value = new string(chars, 0, count);
        }
        catch (DecoderFallbackException)
        {
            value = Encoding.GetEncoding(1251).GetString(data[..Math.Min(length, limit + 1)]);
            if (!value.Any(c => c is >= 'А' and <= 'я'))
            {
                throw new InvalidDataException();
            }
        }

        if (value.Any(c => char.IsControl(c) && c is not ('\t' or '\n' or '\r' or '\f')))
        {
            throw new InvalidDataException();
        }

        return value;
    }
}
