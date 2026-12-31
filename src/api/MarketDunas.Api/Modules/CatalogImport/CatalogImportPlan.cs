using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Modules.Catalog;

namespace MarketDunas.Api.Modules.CatalogImport;

/// <summary>Producto listo para registrarse. <c>Category</c> es el nombre; nulo si el archivo no lo indica. El código de barras nunca se deduce del SKU.</summary>
public sealed record ImportedProduct(int Row, string Code, string Name, string? Brand, string? Category, string UnitCode, decimal? SalePrice, string? Barcode);

public sealed record ImportIssue(int Row, string? Code, string? Name, string Message);

public sealed record MergedCategory(string From, string To);

/// <summary>
/// Interpreta el reporte de stock del sistema de ventas. Función pura: no consulta la base ni guarda nada.
/// No importa existencias (son de una fecha pasada), costos ni márgenes.
/// </summary>
public sealed partial record CatalogImportPlan(
    int Rows,
    IReadOnlyList<ImportedProduct> Products,
    IReadOnlyList<ImportIssue> Rejected,
    IReadOnlyList<ImportIssue> Warnings,
    IReadOnlyList<MergedCategory> MergedCategories)
{
    public const string UnitEach = "und";
    public const string UnitKilogram = "kg";

    /// <summary>Venta por peso: «… X KG» sin número. «X 5 KG» es una bolsa y se cuenta por unidad.</summary>
    [GeneratedRegex(@"X ?KG\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SoldByWeight();

    /// <exception cref="InvalidDataException">No se encontró la fila de encabezados esperada.</exception>
    public static CatalogImportPlan Build(IReadOnlyList<SheetRow> rows)
    {
        var (header, columns) = FindHeader(rows);
        var data = rows.Skip(header + 1).Where(row => row.Cells.Count > 0).ToList();
        var (categories, merged) = MergeCategories(data.Select(row => Cell(row, "tipo de producto")).Where(name => name.Length > 0));

        var products = new List<ImportedProduct>();
        var rejected = new List<ImportIssue>();
        var warnings = new List<ImportIssue>();
        var codes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var barcodeRows = data.Where(row => Cell(row, "sku").Length > 0).ToLookup(row => Cell(row, "código de barras"), row => row.Number, StringComparer.OrdinalIgnoreCase);
        foreach (var row in data)
        {
            var code = Cell(row, "sku");
            var family = Cell(row, "producto");
            var variant = Cell(row, "variante").Replace("\"\"", "\"", StringComparison.Ordinal);
            var name = variant.StartsWith(family, StringComparison.OrdinalIgnoreCase) ? variant : $"{family} {variant}".Trim();
            var type = Cell(row, "tipo de producto");
            var problem = Reject(code, name, type, codes);
            if (problem is not null)
            {
                rejected.Add(new ImportIssue(row.Number, Nullable(code), Nullable(name), problem));
                continue;
            }

            codes[code] = row.Number;
            void Warn(string message) => warnings.Add(new ImportIssue(row.Number, code, name, message));

            if (!names.TryAdd(name, row.Number))
            {
                Warn($"Mismo nombre que la fila {names[name]}, con otro SKU. Se registran ambos.");
            }

            if (type.Length == 0)
            {
                Warn("Sin categoría en el archivo.");
            }

            var unit = SoldByWeight().IsMatch(variant) ? UnitKilogram : UnitEach;
            if (unit == UnitEach && TryNumber(Cell(row, "stock"), out var stock) && stock % 1 != 0)
            {
                Warn("Su stock tenía decimales, pero el nombre no indica venta por peso. Revisa la unidad.");
            }

            var brand = Nullable(Cell(row, "marca"));
            if (brand?.Length > CatalogLimits.Brand)
            {
                Warn("La marca es demasiado larga y no se importa.");
                brand = null;
            }

            products.Add(new ImportedProduct(row.Number, code, name, brand, type.Length == 0 ? null : categories[type], unit, ReadPrice(Cell(row, "precio venta bruto"), Warn),
                ReadBarcode(Original(row, "código de barras"), row.Number, barcodeRows, Warn)));
        }

        return new CatalogImportPlan(data.Count, products, rejected, warnings, merged);

        string Cell(SheetRow row, string column) => FieldErrors.Collapse(Original(row, column));

        string Original(SheetRow row, string column) => columns.TryGetValue(column, out var letter) && row.Cells.TryGetValue(letter, out var text) ? text : "";
    }

    private static (int Index, Dictionary<string, string> Columns) FindHeader(IReadOnlyList<SheetRow> rows)
    {
        for (var index = 0; index < Math.Min(rows.Count, 20); index++)
        {
            var columns = new Dictionary<string, string>();
            foreach (var (letter, text) in rows[index].Cells)
            {
                var title = FieldErrors.Collapse(text).ToLowerInvariant();
                columns.TryAdd(title == "codigo de barras" ? "código de barras" : title, letter);
            }

            if (columns.ContainsKey("sku") && columns.ContainsKey("producto") && columns.ContainsKey("variante"))
            {
                return (index, columns);
            }
        }

        throw new InvalidDataException("No se encontraron los encabezados «Producto», «Variante» y «SKU» en las primeras filas.");
    }

    private static string? Reject(string code, string name, string type, Dictionary<string, int> codes) => code switch
    {
        "" => "No tiene SKU.",
        { Length: > CatalogLimits.ProductCode } => $"El SKU supera {CatalogLimits.ProductCode} caracteres.",
        _ when codes.TryGetValue(code, out var first) => $"SKU repetido: ya figura en la fila {first}.",
        _ when name.Length == 0 => "No tiene nombre.",
        _ when name.Length > CatalogLimits.ProductName => $"El nombre supera {CatalogLimits.ProductName} caracteres.",
        _ when type.Length > CatalogLimits.CategoryName => $"La categoría supera {CatalogLimits.CategoryName} caracteres.",
        _ => null,
    };

    private static decimal? ReadPrice(string text, Action<string> warn)
    {
        if (TryNumber(text, out var price) && price > 0 && decimal.Round(price, 2) == price && price < 1_000_000)
        {
            return price;
        }

        warn(text.Length == 0 ? "Sin precio de venta." : "El precio de venta no es válido y no se importa.");
        return null;
    }

    /// <summary>
    /// Conserva el valor exacto del archivo, con sus espacios. Un código que no se puede atribuir con seguridad a un producto no se
    /// importa: se informa para verificarlo.
    /// </summary>
    private static string? ReadBarcode(string text, int row, ILookup<string, int> rows, Action<string> warn)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (Barcode.Problem(text) is { } problem)
        {
            warn($"El código de barras no es válido y no se importa. {problem}");
            return null;
        }

        var others = rows[FieldErrors.Collapse(text)].Where(other => other != row).ToList();
        if (others.Count > 0)
        {
            warn($"El código de barras {text} también figura en la fila {others[0]}. No se asigna a ninguno.");
            return null;
        }

        if (text.Contains(' ') || (text.Contains('.') && TryNumber(text, out _)))
        {
            warn($"El código de barras «{text}» tiene un formato poco común. Se importa tal como está: compruébalo con el envase.");
        }

        return text;
    }

    private static bool TryNumber(string text, out decimal value) => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    /// <summary>
    /// Une las categorías que solo difieren en mayúsculas, tildes o plural («CAFÉ»/«CAFE», «SNACK»/«SNACKS») y conserva la
    /// escritura más usada. Las demás quedan como en el archivo: decidir otras uniones le corresponde al minimarket.
    /// </summary>
    private static (Dictionary<string, string> Names, List<MergedCategory> Merged) MergeCategories(IEnumerable<string> types)
    {
        var names = new Dictionary<string, string>();
        var merged = new List<MergedCategory>();
        foreach (var group in types.CountBy(type => type).GroupBy(type => CategoryKey(type.Key)))
        {
            var ordered = group.OrderByDescending(type => type.Value).ThenBy(type => type.Key, StringComparer.Ordinal).ToList();
            var name = SentenceCase(ordered[0].Key);
            foreach (var (type, _) in ordered)
            {
                names[type] = name;
                if (type != ordered[0].Key)
                {
                    merged.Add(new MergedCategory(type, name));
                }
            }
        }

        return (names, merged);
    }

    internal static string CategoryKey(string name)
    {
        var plain = new string([.. name.Normalize(NormalizationForm.FormD).Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)]);
        return string.Join(' ', plain.ToUpperInvariant().Split(' ').Select(word => word.Length > 3 && word.EndsWith('S') ? word[..^1] : word));
    }

    private static string SentenceCase(string text) => char.ToUpperInvariant(text[0]) + text[1..].ToLowerInvariant();

    private static string? Nullable(string text) => text.Length == 0 ? null : text;
}
