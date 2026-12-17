using System.Text;

namespace AgentBridge.Files;

/// <summary>Результат локального разбора без путей и доступа к исходному потоку.</summary>
public class FileReport
{
    /// <summary>Размер порции для передачи модели в символах UTF-16.</summary>
    public const int PAGE = 12000;

    internal FileReport(string name, string format, IReadOnlyList<FilePart> parts)
    {
        Name = name;
        Format = format;
        Parts = parts;
        Text = string.Join("\n\n", parts.Select((p, index) => $"[{index + 1}] {p.Name} ({p.Format})\n{p.Text}"));
    }

    /// <summary>Имя вложения для отображения.</summary>
    public string Name { get; }

    /// <summary>Определённый формат контейнера.</summary>
    public string Format { get; }

    /// <summary>Доступные части в порядке чтения.</summary>
    public IReadOnlyList<FilePart> Parts { get; }

    /// <summary>Извлечённый текст с заголовками частей.</summary>
    public string Text { get; }

    /// <summary>Возвращает ограниченную порцию текста документа или конкретной записи по номеру с единицы.</summary>
    public string Read(int offset, int entry = 0)
    {
        string source = Text;
        if (entry < 0 || entry > Parts.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(entry));
        }

        if (entry > 0)
        {
            source = Parts[entry - 1].Text;
        }

        if (offset < 0 || offset > source.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        int length = Math.Min(PAGE, source.Length - offset);
        if (length > 0 && char.IsHighSurrogate(source[offset + length - 1]))
        {
            length--;
        }

        return source.Substring(offset, length);
    }

    /// <summary>Ищет буквальную фразу без учёта регистра, возвращая фрагменты с позициями.</summary>
    public string Search(string phrase, int offset)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phrase);
        if (offset < 0 || offset > Text.Length || phrase.Length > 256)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        StringBuilder hits = new();
        while (offset < Text.Length && hits.Length < PAGE - 800)
        {
            int position = Text.IndexOf(phrase, offset, StringComparison.OrdinalIgnoreCase);
            if (position < 0)
            {
                break;
            }

            int start = Math.Max(0, position - 180);
            int end = Math.Min(Text.Length, position + phrase.Length + 240);
            if (char.IsLowSurrogate(Text[start]))
            {
                start++;
            }

            if (char.IsHighSurrogate(Text[end - 1]))
            {
                end--;
            }

            hits.Append(position).Append(": ").AppendLine(Text[start..end]);
            offset = position + phrase.Length;
        }

        return hits.ToString();
    }
}
