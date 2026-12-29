using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Catalog;

/// <summary>Resultado de una escritura: el producto guardado o el problema que lo impidió.</summary>
public sealed record ProductResult(Product? Product, ProblemHttpResult? Problem);

public sealed class ProductService(MarketDunasDbContext db)
{
    public async Task<ProductResult> CreateAsync(ProductRequest request, CancellationToken cancellationToken)
    {
        var errors = ProductInput.Validate(request, out var input);
        if (request.Version is not null)
        {
            errors["version"] = "No se envía al crear un producto.";
        }

        if (input is null || errors.Count > 0)
        {
            return Invalid(errors);
        }

        var (resolved, problem) = await ResolveReferencesAsync(input, cancellationToken);
        if (resolved is null)
        {
            return new ProductResult(null, problem);
        }

        var product = new Product { Code = resolved.Code, Name = resolved.Name, UnitCode = resolved.UnitCode };
        resolved.ApplyTo(product);
        db.Products.Add(product);
        return await SaveAsync(product, cancellationToken);
    }

    public async Task<ProductResult> UpdateAsync(int id, ProductRequest request, CancellationToken cancellationToken)
    {
        var errors = ProductInput.Validate(request, out var input);
        var version = ReadVersion(request.Version, errors);
        if (input is null || errors.Count > 0)
        {
            return Invalid(errors);
        }

        var (product, notEditable) = await FindForEditAsync(id, version, cancellationToken);
        if (product is null)
        {
            return new ProductResult(null, notEditable);
        }

        var (resolved, problem) = await ResolveReferencesAsync(input, cancellationToken);
        if (resolved is null)
        {
            return new ProductResult(null, problem);
        }

        resolved.ApplyTo(product);
        return await SaveAsync(product, cancellationToken);
    }

    public async Task<ProductResult> SetActiveAsync(int id, ProductVersionRequest request, bool isActive, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string>();
        var version = ReadVersion(request.Version, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var (product, problem) = await FindForEditAsync(id, version, cancellationToken);
        if (product is null)
        {
            return new ProductResult(null, problem);
        }

        product.IsActive = isActive;
        return await SaveAsync(product, cancellationToken);
    }

    public static ProblemHttpResult NotFound() =>
        ApiProblems.Create(StatusCodes.Status404NotFound, "product_not_found", "El producto no existe.");

    private async Task<(Product? Product, ProblemHttpResult? Problem)> FindForEditAsync(int id, byte[] version, CancellationToken cancellationToken)
    {
        var product = await db.Products.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (product is null)
        {
            return (null, NotFound());
        }

        // Se compara aquí porque EF Core no verifica la versión cuando la edición no cambia ningún dato.
        // Un cambio posterior a esta lectura lo detecta SaveChanges.
        return product.Version.AsSpan().SequenceEqual(version) ? (product, null) : (null, Changed());
    }

    /// <summary>Comprueba las referencias y toma el código de unidad tal como está guardado (la base no distingue mayúsculas; el frontend sí).</summary>
    private async Task<(ProductInput? Input, ProblemHttpResult? Problem)> ResolveReferencesAsync(ProductInput input, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string>();
        var unitCode = await db.Units.Where(unit => unit.Code == input.UnitCode).Select(unit => unit.Code).SingleOrDefaultAsync(cancellationToken);
        if (unitCode is null)
        {
            errors["unitCode"] = "La unidad de medida no existe.";
        }

        if (input.CategoryId is { } categoryId && !await db.Categories.AnyAsync(category => category.Id == categoryId, cancellationToken))
        {
            errors["categoryId"] = "La categoría no existe.";
        }

        if (input.SupplierId is { } supplierId && !await db.Suppliers.AnyAsync(supplier => supplier.Id == supplierId, cancellationToken))
        {
            errors["supplierId"] = "El proveedor no existe.";
        }

        return unitCode is null || errors.Count > 0
            ? (null, ApiProblems.Create(StatusCodes.Status422UnprocessableEntity, "unknown_reference", "El producto usa datos que no existen.", errors))
            : (input with { UnitCode = unitCode }, null);
    }

    private async Task<ProductResult> SaveAsync(Product product, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new ProductResult(product, null);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ProductResult(null, Changed());
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 } sql
            && sql.Message.Contains(ProductConfiguration.UniqueCodeIndex, StringComparison.Ordinal))
        {
            return new ProductResult(null, ApiProblems.Create(
                StatusCodes.Status409Conflict, "product_code_exists", "Ya existe un producto con ese código."));
        }
    }

    private static byte[] ReadVersion(string? text, Dictionary<string, string> errors)
    {
        if (!ProductInput.TryParseVersion(text, out var version))
        {
            errors["version"] = "Debe enviarse la versión recibida al consultar el producto.";
        }

        return version;
    }

    private static ProductResult Invalid(Dictionary<string, string> errors) =>
        new(null, ApiProblems.Create(StatusCodes.Status400BadRequest, "invalid_product", "Hay datos del producto que corregir.", errors));

    private static ProblemHttpResult Changed() =>
        ApiProblems.Create(StatusCodes.Status409Conflict, "product_changed", "El producto cambió después de consultarlo. Vuelve a cargarlo.");
}
