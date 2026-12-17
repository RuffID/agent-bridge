using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace AgentBridge.Files;

/// <summary>Собирает пакеты OOXML и заменяет изменённые части, сохраняя остальные данные оригинала.</summary>
internal static class OfficePackage
{
    internal static readonly XNamespace Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    internal static readonly XNamespace Excel = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    internal static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Types = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const string DOC = "word/document.xml";
    private const string BOOK = "xl/workbook.xml";
    private const string SHEET = "xl/worksheets/sheet1.xml";

    internal static byte[] Create(string text, bool workbook, CancellationToken token, bool allowFormulas = true)
    {
        using MemoryStream result = new();
        using (ZipArchive zip = new(result, ZipArchiveMode.Create, true))
        {
            string primary = workbook ? BOOK : DOC;
            string type = workbook ? "spreadsheetml.sheet.main" : "wordprocessingml.document.main";
            XElement types = new(Types + "Types",
                new XElement(Types + "Default", new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(Types + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                ContentType(primary, type));

            Write(zip, "_rels/.rels", Relationship("officeDocument", primary));
            if (workbook)
            {
                types.Add(ContentType(SHEET, "spreadsheetml.worksheet"));
                Write(zip, BOOK, new XElement(Excel + "workbook",
                    new XElement(Excel + "sheets", new XElement(Excel + "sheet",
                        new XAttribute("name", "Лист1"), new XAttribute("sheetId", 1), new XAttribute(Rel + "id", "rId1")))));
                Write(zip, "xl/_rels/workbook.xml.rels", Relationship("worksheet", "worksheets/sheet1.xml"));
                Write(zip, SHEET, WorkbookEditor.Create(text, token, allowFormulas));
            }
            else
            {
                XElement body = new(Word + "body");
                int paragraphCount = 0;
                foreach (string line in text.ReplaceLineEndings("\n").Split('\n'))
                {
                    token.ThrowIfCancellationRequested();
                    if (++paragraphCount > 20000)
                    {
                        throw new InvalidDataException();
                    }

                    body.Add(new XElement(Word + "p", new XElement(Word + "r",
                        new XElement(Word + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), line))));
                }

                Write(zip, DOC, new XElement(Word + "document", new XAttribute(XNamespace.Xmlns + "w", Word.NamespaceName), body));
            }

            Write(zip, "[Content_Types].xml", types);
        }

        return result.ToArray();
    }

    internal static byte[] Edit(byte[] bytes, bool workbook, IReadOnlyList<FileChange> changes, CancellationToken token)
    {
        using ZipArchive source = new(new MemoryStream(bytes, false));
        Containers.CheckZip(source);
        Dictionary<string, XElement> modified = new(StringComparer.Ordinal);
        HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
        foreach (ZipArchiveEntry entry in source.Entries)
        {
            token.ThrowIfCancellationRequested();
            string path = entry.FullName;
            if (!paths.Add(path) || path.StartsWith('/') || path.Contains('\\') || path.Contains("../", StringComparison.Ordinal)
                || path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) || path.Contains("_xmlsignatures", StringComparison.OrdinalIgnoreCase)
                || path.Contains("externalLinks/", StringComparison.OrdinalIgnoreCase) || path.Contains("embeddings/", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Сложные, подписанные или активные вложения не поддерживаются.");
            }
        }

        XElement types = Load(source, "[Content_Types].xml", token);
        if (types.Descendants().Attributes("ContentType").Any(a => a.Value.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException();
        }

        if (workbook)
        {
            WorkbookEditor.Edit(source, modified, changes, token);
            types.Elements().Where(e => (string?)e.Attribute("PartName") == "/xl/calcChain.xml").Remove();
            modified.Add("[Content_Types].xml", types);
        }
        else
        {
            XElement document = Load(source, DOC, token);
            EditWord(document, changes, token);
            modified.Add(DOC, document);
        }

        using MemoryStream result = new();
        using (ZipArchive destination = new(result, ZipArchiveMode.Create, true))
        {
            foreach (ZipArchiveEntry entry in source.Entries)
            {
                token.ThrowIfCancellationRequested();
                if (workbook && entry.FullName == "xl/calcChain.xml")
                {
                    continue;
                }

                if (modified.TryGetValue(entry.FullName, out XElement? root))
                {
                    Write(destination, entry.FullName, root);
                }
                else
                {
                    using Stream input = entry.Open();
                    using Stream output = destination.CreateEntry(entry.FullName).Open();
                    output.Write(Containers.ReadBytes(input, entry.Length, token));
                }
            }
        }

        return result.ToArray();
    }

    internal static XElement Load(ZipArchive zip, string path, CancellationToken token)
    {
        ZipArchiveEntry entry = zip.GetEntry(path) ?? throw new InvalidDataException("Отсутствует часть документа.");
        if (entry.Length > 8 * 1024 * 1024)
        {
            throw new InvalidDataException();
        }

        using Stream source = entry.Open();
        using MemoryStream data = new(Containers.ReadBytes(source, entry.Length, token), false);
        using XmlReader reader = XmlReader.Create(data, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = entry.Length
        });
        return XElement.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static void EditWord(XElement document, IReadOnlyList<FileChange> changes, CancellationToken token)
    {
        XElement[] paragraphs = document.Descendants(Word + "p").ToArray();
        if ((long)paragraphs.Length * changes.Count > 500000)
        {
            throw new InvalidDataException();
        }

        foreach (FileChange change in changes)
        {
            XElement[]? nodes = null;
            int start = -1;
            foreach (XElement paragraph in paragraphs)
            {
                token.ThrowIfCancellationRequested();
                XElement[] runs = paragraph.Descendants(Word + "t")
                    .Where(e => e.Ancestors(Word + "p").First() == paragraph).ToArray();
                string line = string.Concat(runs.Select(t => t.Value));
                int position = line.IndexOf(change.Target, StringComparison.Ordinal);
                if (position < 0)
                {
                    continue;
                }

                if (nodes is not null || line.IndexOf(change.Target, position + 1, StringComparison.Ordinal) >= 0)
                {
                    throw new InvalidDataException("Фрагмент встречается несколько раз.");
                }

                nodes = runs;
                start = position;
            }

            if (nodes is null || change.Value.Contains('\n') || change.Value.Contains('\r'))
            {
                throw new InvalidDataException("Нужен уникальный фрагмент внутри одного абзаца.");
            }

            int offset = 0;
            int end = start + change.Target.Length;
            foreach (XElement node in nodes)
            {
                string original = node.Value;
                int next = offset + original.Length;
                if (next > start && offset < end)
                {
                    string prefix = offset <= start ? original[..(start - offset)] + change.Value : "";
                    node.Value = prefix + original[Math.Min(original.Length, end - offset)..];
                    node.SetAttributeValue(XNamespace.Xml + "space", "preserve");
                }

                offset = next;
            }
        }
    }

    private static XElement Relationship(string type, string target)
    {
        return new XElement(PackageRel + "Relationships", new XElement(PackageRel + "Relationship",
            new XAttribute("Id", "rId1"), new XAttribute("Type", $"{Rel}/{type}"), new XAttribute("Target", target)));
    }

    private static XElement ContentType(string part, string kind)
    {
        return new XElement(Types + "Override", new XAttribute("PartName", "/" + part),
            new XAttribute("ContentType", $"application/vnd.openxmlformats-officedocument.{kind}+xml"));
    }

    private static void Write(ZipArchive zip, string path, XElement root)
    {
        using Stream output = zip.CreateEntry(path).Open();
        root.Save(output, SaveOptions.DisableFormatting);
    }
}
