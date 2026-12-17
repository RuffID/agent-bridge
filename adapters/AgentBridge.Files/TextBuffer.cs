using System.Text;

namespace AgentBridge.Files;

/// <summary>Накапливает извлечённый текст в пределах общей квоты.</summary>
internal class TextBuffer(int limit, CancellationToken token)
{
    private readonly StringBuilder _text = new();

    internal bool Full => _text.Length >= limit;
    internal int Length => _text.Length;

    /// <summary>Ограничивает вывод, включая пробелы, разделители и метки страниц.</summary>
    internal void Add(string? value)
    {
        token.ThrowIfCancellationRequested();
        if (!string.IsNullOrEmpty(value) && !Full)
        {
            _text.Append(value.AsSpan(0, Math.Min(value.Length, limit - _text.Length)));
        }
    }

    /// <summary>Подготавливает текст для JSON и PostgreSQL без нулевых символов и разрыва пары UTF-16.</summary>
    internal string Finish()
    {
        if (_text.Length > 0 && char.IsHighSurrogate(_text[^1]))
        {
            _text.Length--;
        }

        return _text.ToString().Replace('\0', ' ').Trim();
    }
}
