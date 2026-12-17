using System.Text;
using System.Text.RegularExpressions;

namespace AgentBridge.Files;

/// <summary>Создаёт и изменяет документы в памяти без доступа к путям, интерпретаторам и внешним службам.</summary>
public static class FileComposer
{
    private static readonly HashSet<string> TextTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".csv", ".tsv", ".json", ".xml", ".yaml", ".yml", ".ini", ".log", ".toml",
        ".py", ".cs", ".js", ".ts", ".sql", ".html", ".css", ".sh", ".ps1", ".java", ".cpp", ".go", ".rs"
    };

    /// <summary>Создаёт файл по расширению. Для XLSX нужны строки с табуляцией, для PDF — байты доверенного TTF.</summary>
    public static FileArtifact Create(string name, string content, byte[]? pdfFont = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        ValidateName(name);
        ValidateText(content);
        string extension = Path.GetExtension(name).ToLowerInvariant();
        byte[] bytes = extension switch
        {
            ".docx" => OfficePackage.Create(content, false, token),
            ".xlsx" => OfficePackage.Create(content, true, token),
            ".pdf" when pdfFont is { Length: > 0 } => TextPdf.Build(content, pdfFont, token),
            _ when TextTypes.Contains(extension) => new UTF8Encoding(false, true).GetBytes(content),
            _ => throw new InvalidDataException("Недоступный формат или шрифт.")
        };
        return Finish(name, bytes);
    }

    /// <summary>Экспортирует полный извлечённый текст без разметки исходника. Неполные документы отклоняются.</summary>
    public static FileArtifact ConvertText(FileReport report, string name, byte[]? pdfFont = null, CancellationToken token = default)
    {
        if (report.Parts.Count != 1 || report.Parts[0].Truncated || report.Format is "Zip" or "Rar" or "SevenZip"
            || Path.GetExtension(name).ToLowerInvariant() is not (".txt" or ".md" or ".pdf" or ".docx" or ".xlsx"))
        {
            throw new InvalidDataException("Нужен один документ с полным текстом.");
        }

        string text = report.Parts[0].Text;
        if (name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            // При преобразовании входного текста строки с "=" остаются данными.
            ValidateName(name);
            ValidateText(text);
            if (report.Format != "text" || !text.Contains('\t'))
            {
                throw new InvalidDataException("Для преобразования в Excel нужен текст с табуляциями.");
            }

            return Finish(name, OfficePackage.Create(text, true, token, allowFormulas: false));
        }

        return Create(name, text, pdfFont, token);
    }

    /// <summary>Применяет точечные правки к копии. Для Word и текста каждая искомая строка должна быть уникальна.</summary>
    public static FileArtifact Edit(FileArtifact source, IReadOnlyList<FileChange> changes, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        ValidateName(source.Name);
        if (source.Bytes.Length is 0 or > FileInspector.MAX_BYTES || changes.Count is 0 or > 100
            || changes.Any(c => string.IsNullOrEmpty(c.Target) || c.Value is null)
            || changes.Sum(c => (long)c.Target.Length + c.Value.Length) > FileInspector.MAX_TEXT)
        {
            throw new InvalidDataException("Проверьте размер и список правок.");
        }

        string extension = Path.GetExtension(source.Name).ToLowerInvariant();
        if (extension is ".docx" or ".xlsx")
        {
            return Finish(source.Name, OfficePackage.Edit(source.Bytes, extension == ".xlsx", changes, token));
        }

        if (!TextTypes.Contains(extension))
        {
            throw new InvalidDataException("Этот формат нельзя изменить напрямую.");
        }

        Encoding encoding = DetectEncoding(source.Bytes);
        string text = encoding.GetString(source.Bytes.AsSpan(encoding.Preamble.Length));
        ValidateText(text);
        foreach (FileChange change in changes)
        {
            token.ThrowIfCancellationRequested();
            string target = change.Target;
            string value = change.Value;
            if (text.Contains("\r\n", StringComparison.Ordinal))
            {
                target = target.ReplaceLineEndings("\r\n");
                value = value.ReplaceLineEndings("\r\n");
            }

            int index = text.IndexOf(target, StringComparison.Ordinal);
            if (index < 0 || text.IndexOf(target, index + 1, StringComparison.Ordinal) >= 0)
            {
                throw new InvalidDataException("Уточните фрагмент для замены.");
            }

            text = string.Concat(text.AsSpan(0, index), value, text.AsSpan(index + target.Length));
            ValidateText(text);
        }

        return Finish(source.Name, [.. encoding.Preamble, .. encoding.GetBytes(text)]);
    }

    /// <summary>Исключает пути, управляющие символы и неоднозначные расширения.</summary>
    internal static void ValidateName(string name)
    {
        if (name.Length is 0 or > 128 || !Regex.IsMatch(name, @"\A[\p{L}\p{N}_][\p{L}\p{M}\p{N} _.()+-]*\.[a-zA-Z0-9]+\z"))
        {
            throw new InvalidDataException("Недопустимое имя файла.");
        }
    }

    private static void ValidateText(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > FileInspector.MAX_TEXT || text.Contains('\0'))
        {
            throw new InvalidDataException("Файл пуст или превышает ограничение текста.");
        }
    }

    private static FileArtifact Finish(string name, byte[] bytes)
    {
        if (bytes.Length is 0 or > FileInspector.MAX_BYTES)
        {
            throw new InvalidDataException("Неверный размер результата.");
        }

        return new FileArtifact(name, bytes);
    }

    private static Encoding DetectEncoding(byte[] data)
    {
        foreach (Encoding candidate in new Encoding[]
                 {
                     new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true),
                     new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true), new UTF8Encoding(true, true)
                 })
        {
            if (data.AsSpan().StartsWith(candidate.Preamble))
            {
                return candidate;
            }
        }

        UTF8Encoding utf8 = new(false, true);
        try
        {
            _ = utf8.GetCharCount(data);
            return utf8;
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1251, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        }
    }
}
