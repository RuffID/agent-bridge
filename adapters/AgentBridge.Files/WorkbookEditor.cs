using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using static AgentBridge.Files.OfficePackage;

namespace AgentBridge.Files;

/// <summary>Записывает строки TSV и значения по адресам без запуска вычислений.</summary>
internal static class WorkbookEditor
{
    private static readonly Regex Address = new(@"^([A-Z]{1,3})([1-9][0-9]{0,6})(?::\1([1-9][0-9]{0,6}))?\z",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    internal static XElement Create(string text, CancellationToken token, bool allowFormulas)
    {
        XElement data = new(Excel + "sheetData");
        int number = 0;
        int total = 0;
        foreach (string line in text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n'))
        {
            token.ThrowIfCancellationRequested();
            XElement row = new(Excel + "row", new XAttribute("r", ++number));
            int column = 0;
            foreach (string value in line.Split('\t'))
            {
                if (++total > 50000 || ++column > 4096)
                {
                    throw new InvalidDataException();
                }

                string label = "";
                for (int i = column; i > 0; i = (i - 1) / 26)
                {
                    label = (char)('A' + (i - 1) % 26) + label;
                }

                XElement cell = new(Excel + "c", new XAttribute("r", label + number));
                Assign(cell, value, allowFormulas);
                row.Add(cell);
            }

            data.Add(row);
        }

        return new XElement(Excel + "worksheet", data);
    }

    internal static void Edit(ZipArchive zip, Dictionary<string, XElement> modified,
        IReadOnlyList<FileChange> changes, CancellationToken token)
    {
        const string RELATIONS = "xl/_rels/workbook.xml.rels";
        const string BOOK = "xl/workbook.xml";
        XElement book = Load(zip, BOOK, token);
        XElement relations = Load(zip, RELATIONS, token);
        relations.Elements().Where(e => ((string?)e.Attribute("Type"))?.EndsWith("/calcChain", StringComparison.Ordinal) == true).Remove();
        modified.Add(RELATIONS, relations);
        modified.Add(BOOK, book);
        XElement? calc = book.Element(Excel + "calcPr");
        if (calc is null)
        {
            calc = new XElement(Excel + "calcPr");
            XElement sheets = book.Element(Excel + "sheets") ?? throw new InvalidDataException();
            (book.Element(Excel + "definedNames") ?? sheets).AddAfterSelf(calc);
        }

        calc.SetAttributeValue("fullCalcOnLoad", 1);
        calc.SetAttributeValue("calcMode", "auto");
        int remaining = 5000;
        int size = 0;
        foreach (FileChange change in changes)
        {
            token.ThrowIfCancellationRequested();
            int split = change.Target.LastIndexOf('!');
            string sheetName = split < 0 ? "" : change.Target[..split];
            Match match = Address.Match(change.Target[(split + 1)..].ToUpperInvariant());
            if (!match.Success || change.Value.Length > 32767)
            {
                throw new InvalidDataException("Укажите лист и адрес, например Лист1!B2.");
            }

            XElement[] candidates = book.Descendants(Excel + "sheet")
                .Where(e => sheetName.Length == 0 || (string?)e.Attribute("name") == sheetName).ToArray();
            if (candidates.Length != 1 || candidates[0].Attribute(Rel + "id") is not { } id)
            {
                throw new InvalidDataException("Нужно точное имя листа.");
            }

            XElement link = relations.Elements().Single(e => (string?)e.Attribute("Id") == id.Value);
            string target = (string?)link.Attribute("Target") ?? throw new InvalidDataException();
            string path = target.StartsWith('/') ? target[1..] : "xl/" + target;
            if (!path.StartsWith("xl/worksheets/", StringComparison.Ordinal))
            {
                throw new InvalidDataException();
            }

            if (!modified.TryGetValue(path, out XElement? sheet))
            {
                sheet = Load(zip, path, token);
                sheet.Element(Excel + "dimension")?.Remove();
                sheet.Descendants(Excel + "f").Select(f => f.Parent?.Element(Excel + "v")).Remove();
                modified.Add(path, sheet);
            }

            XElement data = sheet.Element(Excel + "sheetData") ?? throw new InvalidDataException();
            string column = match.Groups[1].Value;
            int first = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            int last = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : first;
            if (first > last || last > 100000 || Column(column) > 4096 || last - first >= remaining)
            {
                throw new InvalidDataException("Слишком большой диапазон.");
            }

            Dictionary<int, XElement> rows = data.Elements(Excel + "row").ToDictionary(r => (int)r.Attribute("r")!);
            for (int n = first; n <= last; n++)
            {
                token.ThrowIfCancellationRequested();
                remaining--;
                string value = change.Value.Replace("{row}", n.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
                size += value.Length;
                if (size > FileInspector.MAX_TEXT)
                {
                    throw new InvalidDataException();
                }

                if (!rows.TryGetValue(n, out XElement? row))
                {
                    row = new XElement(Excel + "row", new XAttribute("r", n));
                    Insert(data, row, data.Elements(Excel + "row").FirstOrDefault(r => (int)r.Attribute("r")! > n));
                }

                row.Attribute("spans")?.Remove();
                string address = column + n;
                XElement? cell = row.Elements(Excel + "c").FirstOrDefault(c => (string?)c.Attribute("r") == address);
                if (cell is null)
                {
                    cell = new XElement(Excel + "c", new XAttribute("r", address));
                    Insert(row, cell, row.Elements(Excel + "c").FirstOrDefault(c => Column((string)c.Attribute("r")!) > Column(column))
                        ?? row.Element(Excel + "extLst"));
                }

                if (cell.Element(Excel + "f")?.Attribute("t") is { Value: "array" or "shared" })
                {
                    throw new InvalidDataException("Групповая формула не поддерживается.");
                }

                Assign(cell, value);
            }
        }
    }

    private static void Insert(XElement parent, XElement item, XElement? before)
    {
        if (before is null)
        {
            parent.Add(item);
        }
        else
        {
            before.AddBeforeSelf(item);
        }
    }

    private static int Column(string address)
    {
        int result = 0;
        foreach (char c in address.TakeWhile(char.IsAsciiLetterUpper))
        {
            result = checked(result * 26 + c - 'A' + 1);
        }

        return result;
    }

    private static void Assign(XElement cell, string value, bool allowFormulas = true)
    {
        if (value.Length > 32767)
        {
            throw new InvalidDataException();
        }

        cell.RemoveNodes();
        cell.Attribute("t")?.Remove();
        if (allowFormulas && value.StartsWith('='))
        {
            // Разрешены только арифметика, ссылки в пределах листа и ограниченный набор агрегатов.
            string formula = value[1..].ToUpperInvariant();
            if (formula.Length is 0 or > 1024 || !Regex.IsMatch(formula,
                    @"\A(?:[A-Z]{1,3}[1-9][0-9]{0,6}|(?:SUM|MIN|MAX|AVERAGE|ROUND|COUNT)\(|[0-9.+*/(),: ^%-])+\z",
                    RegexOptions.NonBacktracking))
            {
                throw new InvalidDataException("Неподдерживаемая формула.");
            }

            cell.Add(new XElement(Excel + "f", formula));
        }
        else if (Regex.IsMatch(value, @"\A-?(0|[1-9][0-9]{0,14})(\.[0-9]+)?\z", RegexOptions.NonBacktracking))
        {
            cell.Add(new XElement(Excel + "v", value));
        }
        else
        {
            cell.SetAttributeValue("t", "inlineStr");
            cell.Add(new XElement(Excel + "is", new XElement(Excel + "t",
                new XAttribute(XNamespace.Xml + "space", "preserve"), value)));
        }
    }
}
