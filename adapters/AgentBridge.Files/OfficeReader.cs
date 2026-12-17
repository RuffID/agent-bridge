using System.Globalization;
using System.IO.Compression;
using System.Xml;
using ExcelDataReader;

namespace AgentBridge.Files;

/// <summary>Читает текст документа, слайды и табличные значения. Внешние связи, макросы и формулы не исполняются.</summary>
internal static class OfficeReader
{
    /// <summary>Отличает офисный пакет от произвольного ZIP по известным частям.</summary>
    internal static bool IsOffice(ZipArchive zip)
    {
        return zip.GetEntry("word/document.xml") is not null || zip.GetEntry("xl/workbook.xml") is not null
            || zip.GetEntry("ppt/presentation.xml") is not null || zip.GetEntry("content.xml") is not null;
    }

    /// <summary>Открывает только поддерживаемые части офисных файлов.</summary>
    internal static string Read(byte[] data, TextBuffer output, CancellationToken token)
    {
        using ZipArchive zip = new(new MemoryStream(data, false));

        Containers.CheckZip(zip);
        if (zip.GetEntry("word/document.xml") is { } document)
        {
            ReadXml(document, output, token);
            return "DOCX";
        }

        if (zip.GetEntry("ppt/presentation.xml") is not null)
        {
            IEnumerable<ZipArchiveEntry> slides = zip.Entries.Where(e => e.FullName.StartsWith("ppt/slides/slide", StringComparison.Ordinal)
                && e.Name.EndsWith(".xml", StringComparison.Ordinal));
            foreach (ZipArchiveEntry slide in slides.OrderBy(e => e.Name.Length).ThenBy(e => e.Name, StringComparer.Ordinal))
            {
                if (output.Full)
                {
                    break;
                }

                output.Add($"\n[{slide.Name}]\n");
                ReadXml(slide, output, token);
            }

            return "PPTX";
        }

        if (zip.GetEntry("xl/workbook.xml") is not null)
        {
            ReadTable(data, output, token);
            foreach (ZipArchiveEntry sheet in zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal)))
            {
                if (output.Full)
                {
                    break;
                }

                ReadXml(sheet, output, token, formulas: true);
            }

            return "XLSX";
        }

        if (zip.GetEntry("content.xml") is { } content)
        {
            ReadXml(content, output, token, openDocument: true);
            return "OpenDocument";
        }

        throw new InvalidDataException();
    }

    /// <summary>Извлекает значения листов с сохранением пустых ячеек и границ строк.</summary>
    internal static void ReadTable(byte[] data, TextBuffer output, CancellationToken token)
    {
        using MemoryStream source = new(data, false);
        using IExcelDataReader excel = ExcelReaderFactory.CreateReader(source, new ExcelReaderConfiguration { SinglePassMode = true });

        int rows = 0;
        do
        {
            output.Add($"\n[Лист {excel.Name}]\n");
            while (!output.Full && excel.Read())
            {
                token.ThrowIfCancellationRequested();
                if (++rows > 100000 || excel.FieldCount > 4096)
                {
                    throw new InvalidDataException();
                }

                output.Add($"{excel.Depth + 1}: ");
                for (int i = 0; i < excel.FieldCount && !output.Full; i++)
                {
                    if (i > 0)
                    {
                        output.Add("\t");
                    }

                    output.Add(Convert.ToString(excel.GetValue(i), CultureInfo.InvariantCulture));
                }

                output.Add("\n");
            }
        }
        while (!output.Full && excel.NextResult());
    }

    /// <summary>Считывает только видимый текст и подписи. DTD и разрешение внешних ресурсов отключены.</summary>
    private static void ReadXml(ZipArchiveEntry entry, TextBuffer output, CancellationToken token,
        bool formulas = false, bool openDocument = false)
    {
        using Stream source = entry.Open();
        using MemoryStream input = new(Containers.ReadBytes(source, entry.Length, token), false);
        using XmlReader reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = FileInspector.MAX_BYTES
        });

        string? cell = null;
        bool capture = false;
        while (!output.Full && reader.Read())
        {
            token.ThrowIfCancellationRequested();
            if (reader.Depth > 128)
            {
                throw new InvalidDataException();
            }

            string tag = reader.LocalName;
            if (reader.NodeType == XmlNodeType.Element)
            {
                if (formulas && tag == "c")
                {
                    cell = reader.GetAttribute("r");
                }

                if (formulas && tag == "f" && !reader.IsEmptyElement)
                {
                    output.Add($"\n{entry.Name} {cell} = ");
                }

                capture = !reader.IsEmptyElement && (formulas && tag == "f" || !formulas && tag == "t");
                if (!formulas && tag is "br" or "cr" or "line-break")
                {
                    output.Add("\n");
                }
                else if (!formulas && tag == "tab")
                {
                    output.Add("\t");
                }
            }
            else if (reader.NodeType == XmlNodeType.EndElement)
            {
                capture = false;
                if (!formulas && tag is "p" or "tr" or "table-row")
                {
                    output.Add("\n");
                }
                else if (!formulas && tag is "tc" or "table-cell")
                {
                    output.Add("\t");
                }
            }
            else if ((capture || openDocument) && reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace)
            {
                output.Add(reader.Value);
            }
        }
    }
}
