using System.Globalization;
using System.Text;

namespace AgentBridge.Files;

/// <summary>Извлекает текст RTF с Unicode и кодовыми страницами, пропуская служебные группы и вложения.</summary>
internal static class RichText
{
    /// <summary>Обрабатывает группы без рекурсии и без загрузки объектов документа.</summary>
    internal static void Read(byte[] data, TextBuffer text, CancellationToken token)
    {
        string raw = Encoding.Latin1.GetString(data);
        Encoding encoding = Encoding.GetEncoding(1252);
        Stack<(bool Skip, int Fallback)> groups = new();
        bool skip = false;
        int fallback = 1;
        int discard = 0;
        for (int i = 0; i < raw.Length && !text.Truncated; i++)
        {
            token.ThrowIfCancellationRequested();
            char c = raw[i];
            if (c == '{')
            {
                if (groups.Count >= 128)
                {
                    throw new InvalidDataException();
                }

                groups.Push((skip, fallback));
                continue;
            }

            if (c == '}')
            {
                (skip, fallback) = groups.Pop();
                continue;
            }

            if (c is '\r' or '\n')
            {
                continue;
            }

            if (c != '\\')
            {
                if (!skip && discard == 0)
                {
                    text.Add(encoding.GetString(data, i, 1));
                }

                discard = Math.Max(0, discard - 1);
                continue;
            }

            c = raw[++i];
            if (c == '*')
            {
                skip = true;
                continue;
            }

            if (!char.IsAsciiLetter(c))
            {
                byte symbol = (byte)c;
                if (c == '\'')
                {
                    symbol = byte.Parse(raw.AsSpan(i + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    i += 2;
                }

                if (!skip && discard == 0)
                {
                    text.Add(encoding.GetString([symbol]));
                }

                discard = Math.Max(0, discard - 1);
                continue;
            }

            int start = i;
            while (i < raw.Length && char.IsAsciiLetter(raw[i]))
            {
                i++;
            }

            string word = raw[start..i];
            start = i;
            if (i < raw.Length && raw[i] == '-')
            {
                i++;
            }

            while (i < raw.Length && char.IsAsciiDigit(raw[i]))
            {
                i++;
            }

            int.TryParse(raw.AsSpan(start, i - start), CultureInfo.InvariantCulture, out int n);
            if (i == raw.Length || raw[i] != ' ')
            {
                i--;
            }

            if (word == "bin")
            {
                if (n < 0 || n >= raw.Length - i)
                {
                    throw new InvalidDataException();
                }

                i += n;
            }
            else if (word is "fonttbl" or "colortbl" or "stylesheet" or "info" or "pict" or "object" or "fldinst" or "listtable")
            {
                skip = true;
            }
            else if (!skip)
            {
                switch (word)
                {
                    case "ansicpg":
                        encoding = Encoding.GetEncoding(n);
                        break;
                    case "uc":
                        fallback = Math.Clamp(n, 0, 16);
                        break;
                    case "u":
                        text.Add(((char)n).ToString());
                        discard = fallback;
                        break;
                    case "line":
                    case "par":
                    case "row":
                        text.Add("\n");
                        break;
                    case "tab":
                    case "cell":
                        text.Add("\t");
                        break;
                }
            }
        }

        // При остановке по лимиту закрывающие скобки могут оставаться в непрочитанном хвосте.
        if (!text.Truncated && groups.Count > 0)
        {
            throw new InvalidDataException();
        }
    }
}
