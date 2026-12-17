using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace AgentBridge.Files;

/// <summary>Верстает извлечённый текст на страницах A4 с встраиванием переданного шрифта.</summary>
internal static class TextPdf
{
    internal static byte[] Build(string text, byte[] fontBytes, CancellationToken token)
    {
        if (text.Length > 100000 || fontBytes.Length > 4 * 1024 * 1024)
        {
            throw new InvalidDataException("Слишком большой объём для текстового PDF.");
        }

        using PdfDocumentBuilder builder = new();
        PdfDocumentBuilder.AddedFont font = builder.AddTrueTypeFont(fontBytes);
        PdfPageBuilder page = builder.AddPage(595, 842);
        int pageNumber = 1;
        int y = 787;
        foreach (string paragraph in text.ReplaceLineEndings("\n").Replace("\t", "    ", StringComparison.Ordinal).Split('\n'))
        {
            int start = 0;
            do
            {
                token.ThrowIfCancellationRequested();
                if (y < 48)
                {
                    if (++pageNumber > 100)
                    {
                        throw new InvalidDataException("Превышено ограничение страниц.");
                    }

                    page = builder.AddPage(595, 842);
                    y = 787;
                }

                PdfPoint point = new(48, y);
                int length = Math.Min(96, paragraph.Length - start);
                while (length > 0 && page.MeasureText(paragraph.Substring(start, length), 11, point, font)[^1].EndBaseLine.X > 547)
                {
                    length -= Math.Min(6, length);
                }

                if (start + length < paragraph.Length)
                {
                    int space = paragraph.AsSpan(start, length).LastIndexOf(' ');
                    if (space > 0)
                    {
                        length = space + 1;
                    }
                }

                if (length > 0)
                {
                    page.AddText(paragraph.Substring(start, length), 11, point, font);
                }
                else if (start < paragraph.Length)
                {
                    throw new InvalidDataException();
                }

                start += length;
                y -= 16;
            }
            while (start < paragraph.Length);
        }

        return builder.Build();
    }
}
