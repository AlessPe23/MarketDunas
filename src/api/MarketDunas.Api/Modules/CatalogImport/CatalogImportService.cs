using System.Security.Cryptography;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;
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
    IReadOnlyList<ImportIssue> Rejected,
    IReadOnlyList<ImportIssue> Warnings,
    IReadOnlyList<ImportSample> Sample);

public sealed record ImportSample(string Code, string Name, string? Category, string UnitCode, string? SalePrice);

public sealed class CatalogImportService(MarketDunasDbContext db)
{
    private const int SampleSize = 10;

    /// <summary>
    /// Analiza el archivo y, si <paramref name="confirmedHash"/> coincide con el del análisis previo, registra los productos
    /// nuevos en una sola transacción. Un código que ya existe no se modifica: no se pisan los cambios hechos en el sistema.
    /// </summary>
    public async Task<Outcome<CatalogImportReport>> RunAsync(byte[] file, string? confirmedHash, bool confirm, CancellationToken cancellationToken)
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
        var existingCodes = (await db.Products.Select(product => product.Code).ToListAsync(cancellationToken)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var categories = (await db.Categories.ToListAsync(cancellationToken)).DistinctBy(category => CatalogImportPlan.CategoryKey(category.Name))
            .ToDictionary(category => CatalogImportPlan.CategoryKey(category.Name));
        var pending = plan.Products.Where(product => !existingCodes.Contains(product.Code)).ToList();
        var newCategories = pending.Select(product => product.Category).OfType<string>().Distinct()
            .Where(name => !categories.ContainsKey(CatalogImportPlan.CategoryKey(name))).Order(StringComparer.CurrentCulture).ToList();

        if (confirm)
        {
            await EnsureUnitsAsync(cancellationToken);
            foreach (var name in newCategories)
            {
                var category = new Category { Name = name };
                categories[CatalogImportPlan.CategoryKey(name)] = category;
                db.Categories.Add(category);
            }

            db.Products.AddRange(pending.Select(product => new Product
            {
                Code = product.Code,
                Name = product.Name,
                Brand = product.Brand,
                Category = product.Category is null ? null : categories[CatalogImportPlan.CategoryKey(product.Category)],
                UnitCode = product.UnitCode,
                SalePrice = product.SalePrice,
            }));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new CatalogImportReport(
            hash, plan.Rows, pending.Count, plan.Products.Count - pending.Count, confirm ? pending.Count : null, newCategories, plan.MergedCategories,
            pending.CountBy(product => product.UnitCode).ToDictionary(), plan.Rejected, plan.Warnings,
            [.. pending.Take(SampleSize).Select(product => new ImportSample(product.Code, product.Name, product.Category, product.UnitCode, Money.Format(product.SalePrice)))]);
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
            (await service.RunAsync(await ReadAsync(request, cancellationToken), null, confirm: false, cancellationToken)).ToOk());
        group.MapPost("/", async (HttpRequest request, CatalogImportService service, CancellationToken cancellationToken, string? fileHash = null) =>
            (await service.RunAsync(await ReadAsync(request, cancellationToken), fileHash, confirm: true, cancellationToken)).ToOk());
    }

    private static async Task<byte[]> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }
}
