using System.IO.Compression;
using System.Xml;

namespace MarketDunas.Api.Modules.CatalogImport;

/// <summary>Fila de una hoja: número de fila en Excel y texto de cada columna ("A", "B"…).</summary>
public sealed record SheetRow(int Number, IReadOnlyDictionary<string, string> Cells);

/// <summary>Lee como texto la primera hoja de un .xlsx, con sus espacios. No evalúa fórmulas ni resuelve contenido externo.</summary>
public static class XlsxReader
{
    private const long MaxUncompressed = 100 * 1024 * 1024;
    private const int MaxRows = 20_000;
    private static readonly XmlReaderSettings Settings = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxUncompressed };

    /// <exception cref="InvalidDataException">El archivo no es un libro de Excel legible o supera los límites.</exception>
    public static List<SheetRow> Read(Stream file)
    {
        try
        {
            using var archive = new ZipArchive(file, ZipArchiveMode.Read);
            var sheet = archive.Entries.Where(entry => entry.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal) && entry.FullName.EndsWith(".xml", StringComparison.Ordinal))
                .OrderBy(entry => entry.FullName.Length).ThenBy(entry => entry.FullName, StringComparer.Ordinal).FirstOrDefault()
                ?? throw new InvalidDataException("El archivo no contiene hojas de cálculo.");
            var strings = archive.GetEntry("xl/sharedStrings.xml") is { } shared ? ReadSharedStrings(shared) : [];
            return ReadRows(sheet, strings);
        }
        catch (XmlException exception)
        {
            throw new InvalidDataException("El contenido del archivo no se pudo leer.", exception);
        }
    }

    private static XmlReader Open(ZipArchiveEntry entry) =>
        entry.Length > MaxUncompressed ? throw new InvalidDataException("El archivo es demasiado grande.") : XmlReader.Create(entry.Open(), Settings);

    private static List<string> ReadSharedStrings(ZipArchiveEntry entry)
    {
        using var reader = Open(entry);
        var strings = new List<string>();
        while (reader.ReadToFollowing("si"))
        {
            using var item = reader.ReadSubtree();
            strings.Add(ReadText(item));
        }

        return strings;
    }

    private static List<SheetRow> ReadRows(ZipArchiveEntry entry, List<string> strings)
    {
        using var reader = Open(entry);
        var rows = new List<SheetRow>();
        var number = 0;
        while (reader.ReadToFollowing("row"))
        {
            if (rows.Count == MaxRows)
            {
                throw new InvalidDataException($"El archivo supera las {MaxRows} filas.");
            }

            number = int.TryParse(reader.GetAttribute("r"), out var declared) ? declared : number + 1;
            var cells = new Dictionary<string, string>();
            using var row = reader.ReadSubtree();
            var column = 0;
            while (row.ReadToFollowing("c"))
            {
                column++;
                var reference = new string([.. (row.GetAttribute("r") ?? "").TakeWhile(char.IsAsciiLetterUpper)]);
                var type = row.GetAttribute("t");
                using var cell = row.ReadSubtree();
                var text = ReadText(cell);
                if (type == "s")
                {
                    text = int.TryParse(text, out var index) && index >= 0 && index < strings.Count ? strings[index] : "";
                }

                if (!string.IsNullOrWhiteSpace(text))
                {
                    cells[reference.Length > 0 ? reference : ColumnName(column)] = text;
                }
            }

            rows.Add(new SheetRow(number, cells));
        }

        return rows;
    }

    /// <summary>Une los textos <c>t</c> (con formato o no) o el valor <c>v</c>; ignora fórmulas y guías fonéticas.</summary>
    private static string ReadText(XmlReader reader)
    {
        var text = "";
        while (!reader.EOF)
        {
            if (reader is { NodeType: XmlNodeType.Element, LocalName: "t" or "v" })
            {
                text += reader.ReadElementContentAsString();
            }
            else if (reader is { NodeType: XmlNodeType.Element, LocalName: "rPh" })
            {
                reader.Skip();
            }
            else
            {
                reader.Read();
            }
        }

        return text;
    }

    private static string ColumnName(int number)
    {
        var name = "";
        for (; number > 0; number = (number - 1) / 26)
        {
            name = (char)('A' + ((number - 1) % 26)) + name;
        }

        return name;
    }
}
