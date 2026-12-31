using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Inventory;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Catalog;

internal static class ProductVersioning
{
    /// <summary>
    /// Los códigos de barras están en otra tabla, así que cambiarlos no renueva la versión del producto por sí solo. Sin esto,
    /// alguien con el formulario ya abierto podría borrarlos sin enterarse.
    /// </summary>
    public static void RenewVersion(this MarketDunasDbContext db, Product product) =>
        db.Entry(product).Property(entity => entity.Name).IsModified = true;
}

public sealed class ProductService(MarketDunasDbContext db)
{
    public async Task<Outcome<Product>> CreateAsync(ProductRequest request, CancellationToken cancellationToken)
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

        var (resolved, problem) = await ResolveReferencesAsync(null, input, cancellationToken);
        if (resolved is null)
        {
            return problem!;
        }

        var product = new Product { Code = resolved.Code, Name = resolved.Name, UnitCode = resolved.UnitCode };
        resolved.ApplyTo(product);
        foreach (var code in resolved.Barcodes ?? [])
        {
            product.Barcodes.Add(new ProductBarcode { Code = code });
        }

        db.Products.Add(product);
        return await SaveAsync(product, cancellationToken);
    }

    public async Task<Outcome<Product>> UpdateAsync(int id, ProductRequest request, CancellationToken cancellationToken)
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
            return notEditable!;
        }

        var (resolved, problem) = await ResolveReferencesAsync(id, input, cancellationToken);
        if (resolved is null)
        {
            return problem!;
        }

        // Las cantidades del historial y de las solicitudes abiertas están en la unidad vigente: cambiarla alteraría su significado.
        if (product.UnitCode != resolved.UnitCode)
        {
            if (await db.StockMovements.AnyAsync(movement => movement.ProductId == id, cancellationToken))
            {
                return ApiProblems.Create(
                    StatusCodes.Status409Conflict, "product_unit_locked", "El producto ya tiene movimientos: su unidad de medida no se puede cambiar.");
            }

            if (await db.StockAdjustmentLines.AnyAsync(line => line.ProductId == id && StockAdjustment.Open.Contains(line.StockAdjustment!.Status), cancellationToken))
            {
                return ApiProblems.Create(
                    StatusCodes.Status409Conflict, "product_unit_locked", "El producto figura en un conteo o una solicitud sin resolver: su unidad de medida no se puede cambiar.");
            }
        }

        resolved.ApplyTo(product);
        ReplaceBarcodes(product, resolved.Barcodes);
        return await SaveAsync(product, cancellationToken);
    }

    public async Task<Outcome<Product>> SetActiveAsync(int id, ProductVersionRequest request, bool isActive, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var version = ReadVersion(request.Version, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var (product, problem) = await FindForEditAsync(id, version, cancellationToken);
        if (product is null)
        {
            return problem!;
        }

        product.IsActive = isActive;
        return await SaveAsync(product, cancellationToken);
    }

    public static ProblemHttpResult NotFound() =>
        ApiProblems.Create(StatusCodes.Status404NotFound, "product_not_found", "El producto no existe.");

    private async Task<(Product? Product, ProblemHttpResult? Problem)> FindForEditAsync(int id, byte[] version, CancellationToken cancellationToken)
    {
        var product = await db.Products.Include(candidate => candidate.Barcodes).SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (product is null)
        {
            return (null, NotFound());
        }

        // Se compara aquí porque EF Core no verifica la versión cuando la edición no cambia ningún dato.
        // Un cambio posterior a esta lectura lo detecta SaveChanges.
        return product.Version.AsSpan().SequenceEqual(version) ? (product, null) : (null, Changed());
    }

    /// <summary>Comprueba las referencias y toma el código de unidad tal como está guardado (la base no distingue mayúsculas; el frontend sí).</summary>
    private async Task<(ProductInput? Input, ProblemHttpResult? Problem)> ResolveReferencesAsync(int? id, ProductInput input, CancellationToken cancellationToken)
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

        if (unitCode is null || errors.Count > 0)
        {
            return (null, ApiProblems.Create(StatusCodes.Status422UnprocessableEntity, "unknown_reference", "El producto usa datos que no existen.", errors));
        }

        if (input.Barcodes is { Count: > 0 } codes)
        {
            var taken = await db.ProductBarcodes.Where(barcode => codes.Contains(barcode.Code) && barcode.ProductId != id)
                .Join(db.Products, barcode => barcode.ProductId, product => product.Id, (barcode, product) => new { barcode.Code, ProductCode = product.Code, product.Name })
                .FirstOrDefaultAsync(cancellationToken);
            if (taken is not null)
            {
                return (null, BarcodeExists($"«{taken.Code}» ya pertenece a {taken.ProductCode} · {taken.Name}."));
            }
        }

        return (input with { UnitCode = unitCode }, null);
    }

    private void ReplaceBarcodes(Product product, IReadOnlyList<string>? codes)
    {
        if (codes is null)
        {
            return;
        }

        var removed = product.Barcodes.Where(barcode => !codes.Contains(barcode.Code, StringComparer.OrdinalIgnoreCase)).ToList();
        var added = codes.Except(product.Barcodes.Select(barcode => barcode.Code), StringComparer.OrdinalIgnoreCase).ToList();
        if (removed.Count + added.Count == 0)
        {
            return;
        }

        db.ProductBarcodes.RemoveRange(removed);
        foreach (var code in added)
        {
            product.Barcodes.Add(new ProductBarcode { Code = code });
        }

        db.RenewVersion(product);
    }

    private async Task<Outcome<Product>> SaveAsync(Product product, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return product;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Changed();
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(ProductConfiguration.UniqueCodeIndex))
        {
            return ApiProblems.Create(StatusCodes.Status409Conflict, "product_code_exists", "Ya existe un producto con ese código.");
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(ProductBarcodeConfiguration.UniqueCodeIndex))
        {
            return BarcodeExists("Uno de los códigos se acaba de registrar en otro producto.");
        }
    }

    private static byte[] ReadVersion(string? text, FieldErrors errors)
    {
        if (!ProductInput.TryParseVersion(text, out var version))
        {
            errors["version"] = "Debe enviarse la versión recibida al consultar el producto.";
        }

        return version;
    }

    private static ProblemHttpResult Invalid(FieldErrors errors) => errors.ToProblem("invalid_product", "Hay datos del producto que corregir.");

    private static ProblemHttpResult BarcodeExists(string detail) =>
        ApiProblems.Create(StatusCodes.Status409Conflict, "barcode_exists", "El código de barras ya está registrado en otro producto.", new Dictionary<string, string> { ["barcodes"] = detail });

    private static ProblemHttpResult Changed() =>
        ApiProblems.Create(StatusCodes.Status409Conflict, "product_changed", "El producto cambió después de consultarlo. Vuelve a cargarlo.");
}
