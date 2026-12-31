using System.Globalization;
using System.Security.Cryptography;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Audit;
using MarketDunas.Api.Modules.Catalog;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.CatalogImport;

/// <summary>Resultado de analizar o confirmar. <c>imported</c> es nulo mientras solo se analiza.</summary>
public sealed record CatalogImportReport(
    string FileHash,
    int Rows,
    int ToCreate,
    int AlreadyRegistered,
    int? Imported,
    IReadOnlyList<string> NewCategories,
    IReadOnlyList<MergedCategory> MergedCategories,
    IReadOnlyDictionary<string, int> Units,
    ImportBarcodes Barcodes,
    IReadOnlyList<ImportIssue> Rejected,
    IReadOnlyList<ImportIssue> Warnings,
    IReadOnlyList<ImportSample> Sample);

/// <summary>
/// Códigos de barras: los que trae el archivo, los que se registran con productos nuevos, los que completan productos que no
/// tenían ninguno y, de estos dos últimos, cuántos no cumplen el dígito de control GS1 (suelen ser códigos internos).
/// </summary>
/// <summary><c>Gs1</c>, <c>Internal</c> y <c>WrongCheckDigit</c> reparten los códigos que se asignan.</summary>
public sealed record ImportBarcodes(int InFile, int ForNew, int ForRegistered, int Gs1, int Internal, int WrongCheckDigit);

public sealed record ImportSample(string Code, string? Barcode, string Name, string? Category, string UnitCode, string? SalePrice);

public sealed class CatalogImportService(MarketDunasDbContext db)
{
    private const int SampleSize = 10;

    /// <summary>
    /// Analiza el archivo y, si <paramref name="confirmedHash"/> coincide con el del análisis previo, registra los productos
    /// nuevos en una sola transacción. De un SKU que ya existe solo se completa el código de barras si no tiene ninguno: no se
    /// pisan los cambios hechos en el sistema.
    /// </summary>
    public async Task<Outcome<CatalogImportReport>> RunAsync(byte[] file, string? fileName, string? confirmedHash, bool confirm, CancellationToken cancellationToken)
    {
        var hash = Convert.ToHexString(SHA256.HashData(file));
        if (confirm && confirmedHash != hash)
        {
            return ApiProblems.Create(StatusCodes.Status409Conflict, "file_changed", "El archivo no es el que se revisó. Vuelve a analizarlo.");
        }

        CatalogImportPlan plan;
        try
        {
            plan = CatalogImportPlan.Build(XlsxReader.Read(new MemoryStream(file)));
        }
        catch (InvalidDataException exception)
        {
            return ApiProblems.Create(StatusCodes.Status422UnprocessableEntity, "unreadable_file", "No se pudo leer el archivo.", new Dictionary<string, string> { ["file"] = exception.Message });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var registered = (await db.Products.Include(product => product.Barcodes).ToListAsync(cancellationToken)).ToDictionary(product => product.Code, StringComparer.OrdinalIgnoreCase);
        var categories = (await db.Categories.ToListAsync(cancellationToken)).DistinctBy(category => CatalogImportPlan.CategoryKey(category.Name))
            .ToDictionary(category => CatalogImportPlan.CategoryKey(category.Name));
        var pending = plan.Products.Where(product => !registered.ContainsKey(product.Code)).ToList();
        var newCategories = pending.Select(product => product.Category).OfType<string>().Distinct()
            .Where(name => !categories.ContainsKey(CatalogImportPlan.CategoryKey(name))).Order(StringComparer.CurrentCulture).ToList();

        var (barcodes, barcodeWarnings) = AssignBarcodes(plan, registered);

        if (confirm)
        {
            await EnsureUnitsAsync(cancellationToken);
            foreach (var name in newCategories)
            {
                var category = new Category { Name = name };
                categories[CatalogImportPlan.CategoryKey(name)] = category;
                db.Categories.Add(category);
            }

            db.Products.AddRange(pending.Select(product => WithBarcode(barcodes.GetValueOrDefault(product.Code), new Product
            {
                Code = product.Code,
                Name = product.Name,
                Brand = product.Brand,
                Category = product.Category is null ? null : categories[CatalogImportPlan.CategoryKey(product.Category)],
                UnitCode = product.UnitCode,
                SalePrice = product.SalePrice,
            })));
            foreach (var (code, barcode) in barcodes)
            {
                if (registered.TryGetValue(code, out var product))
                {
                    WithBarcode(barcode, product);
                    db.RenewVersion(product);
                }
            }

            db.AuditImport(CleanFileName(fileName), [
                new AuditChange("fileHash", null, hash),
                new AuditChange("rows", null, Count(plan.Rows)),
                new AuditChange("products", null, Count(pending.Count)),
                new AuditChange("barcodes", null, Count(barcodes.Count)),
                new AuditChange("rejected", null, Count(plan.Rejected.Count)),
            ]);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException
                || exception.IsDuplicate(ProductConfiguration.UniqueCodeIndex) || exception.IsDuplicate(ProductBarcodeConfiguration.UniqueCodeIndex))
            {
                return ApiProblems.Create(StatusCodes.Status409Conflict, "catalog_changed", "El catálogo cambió durante la importación. No se guardó nada: vuelve a revisar el archivo.");
            }

            await transaction.CommitAsync(cancellationToken);
        }

        return new CatalogImportReport(
            hash, plan.Rows, pending.Count, plan.Products.Count - pending.Count, confirm ? pending.Count : null, newCategories, plan.MergedCategories,
            pending.CountBy(product => product.UnitCode).ToDictionary(), BarcodeFigures(plan, barcodes, pending), plan.Rejected,
            [.. plan.Warnings.Concat(barcodeWarnings).OrderBy(issue => issue.Row)],
            [.. pending.Take(SampleSize).Select(product => new ImportSample(product.Code, barcodes.GetValueOrDefault(product.Code), product.Name, product.Category, product.UnitCode, Money.Format(product.SalePrice)))]);
    }

    /// <summary>Decide qué código de barras recibe cada SKU. Nunca reemplaza uno registrado ni toma el de otro producto.</summary>
    private static (Dictionary<string, string> Assigned, List<ImportIssue> Warnings) AssignBarcodes(CatalogImportPlan plan, Dictionary<string, Product> registered)
    {
        var assigned = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var warnings = new List<ImportIssue>();
        // SQL Server no distingue los espacios finales al comparar: «A» y «A » serían el mismo código.
        var owners = registered.Values.SelectMany(product => product.Barcodes.Select(barcode => (barcode.Code, Product: product)))
            .ToDictionary(item => item.Code.TrimEnd(), item => item.Product, StringComparer.OrdinalIgnoreCase);
        foreach (var product in plan.Products)
        {
            if (product.Barcode is not { } barcode)
            {
                continue;
            }

            var current = registered.GetValueOrDefault(product.Code);
            if (owners.TryGetValue(barcode.TrimEnd(), out var owner))
            {
                if (owner != current)
                {
                    warnings.Add(new ImportIssue(product.Row, product.Code, product.Name, $"El código de barras {barcode} ya pertenece a {owner.Code}. No se asigna."));
                }
            }
            else if (current is { Barcodes.Count: > 0 })
            {
                warnings.Add(new ImportIssue(product.Row, product.Code, product.Name, $"Ya tiene otro código de barras registrado. El del archivo ({barcode}) no se agrega."));
            }
            else
            {
                assigned[product.Code] = barcode;
            }
        }

        return (assigned, warnings);
    }

    private static ImportBarcodes BarcodeFigures(CatalogImportPlan plan, Dictionary<string, string> assigned, List<ImportedProduct> pending)
    {
        var forNew = pending.Count(product => assigned.ContainsKey(product.Code));
        var kinds = assigned.Values.CountBy(barcode => Barcode.Classify(barcode.Trim())).ToDictionary();
        return new ImportBarcodes(
            plan.Products.Count(product => product.Barcode is not null), forNew, assigned.Count - forNew,
            kinds.GetValueOrDefault(BarcodeKind.Gs1), kinds.GetValueOrDefault(BarcodeKind.Internal), kinds.GetValueOrDefault(BarcodeKind.WrongCheckDigit));
    }

    private static Product WithBarcode(string? barcode, Product product)
    {
        if (barcode is not null)
        {
            product.Barcodes.Add(new ProductBarcode { Code = barcode });
        }

        return product;
    }

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Solo el nombre: algunos navegadores o clientes envían también la carpeta.</summary>
    private static string CleanFileName(string? fileName)
    {
        var name = FieldErrors.Collapse(fileName?.Split('/', '\\')[^1]);
        return name.Length == 0 ? "Archivo sin nombre" : name;
    }

    private async Task EnsureUnitsAsync(CancellationToken cancellationToken)
    {
        var codes = await db.Units.Select(unit => unit.Code).ToListAsync(cancellationToken);
        if (!codes.Contains(CatalogImportPlan.UnitEach, StringComparer.OrdinalIgnoreCase))
        {
            db.Units.Add(new UnitOfMeasure { Code = CatalogImportPlan.UnitEach, Name = "Unidad", Symbol = "und" });
        }

        if (!codes.Contains(CatalogImportPlan.UnitKilogram, StringComparer.OrdinalIgnoreCase))
        {
            db.Units.Add(new UnitOfMeasure { Code = CatalogImportPlan.UnitKilogram, Name = "Kilogramo", Symbol = "kg", AllowsFractions = true });
        }
    }
}

public static class CatalogImportEndpoints
{
    private const int MaxFileBytes = 10 * 1024 * 1024;

    public static IServiceCollection AddCatalogImportModule(this IServiceCollection services) => services.AddScoped<CatalogImportService>();

    /// <summary>El archivo viaja como cuerpo de la solicitud y no se guarda en el servidor.</summary>
    public static void MapCatalogImportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/catalog-imports").RequireAuthorization(AccessPermissions.ImportCatalog)
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(MaxFileBytes));
        group.MapPost("/preview", async (HttpRequest request, CatalogImportService service, CancellationToken cancellationToken) =>
            (await service.RunAsync(await ReadAsync(request, cancellationToken), null, null, confirm: false, cancellationToken)).ToOk());
        group.MapPost("/", async (HttpRequest request, CatalogImportService service, CancellationToken cancellationToken, string? fileHash = null, string? fileName = null) =>
            (await service.RunAsync(await ReadAsync(request, cancellationToken), fileName, fileHash, confirm: true, cancellationToken)).ToOk());
    }

    private static async Task<byte[]> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }
}
