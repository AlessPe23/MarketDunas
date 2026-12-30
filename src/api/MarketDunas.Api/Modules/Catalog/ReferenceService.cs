using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Inventory;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Catalog;

/// <summary>Listas de apoyo del catálogo. Con identificador nulo se crea; si no, se edita. No se borran: hay productos que las usan.</summary>
public sealed class ReferenceService(MarketDunasDbContext db)
{
    private const int MaxLeadTimeDays = 365;

    public async Task<Outcome<CategoryResponse>> SaveCategoryAsync(int? id, CategoryRequest request, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var name = errors.Required("name", request.Name, CatalogLimits.CategoryName);
        if (errors.Count > 0)
        {
            return errors.ToProblem("invalid_category", "Hay datos de la categoría que corregir.");
        }

        var category = id is null ? new Category { Name = name } : await db.Categories.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound("category_not_found", "La categoría no existe.");
        }

        if (id is null)
        {
            db.Categories.Add(category);
        }

        category.Name = name;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(CategoryConfiguration.UniqueNameIndex))
        {
            return Conflict("category_name_exists", "Ya existe una categoría con ese nombre.");
        }

        return new CategoryResponse(category.Id, category.Name);
    }

    public async Task<Outcome<SupplierResponse>> SaveSupplierAsync(int? id, SupplierRequest request, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var name = errors.Required("name", request.Name, CatalogLimits.SupplierName);
        if (request.LeadTimeDays is < 0 or > MaxLeadTimeDays)
        {
            errors["leadTimeDays"] = $"Debe estar entre 0 y {MaxLeadTimeDays}.";
        }

        if (errors.Count > 0)
        {
            return errors.ToProblem("invalid_supplier", "Hay datos del proveedor que corregir.");
        }

        var supplier = id is null ? new Supplier { Name = name } : await db.Suppliers.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (supplier is null)
        {
            return NotFound("supplier_not_found", "El proveedor no existe.");
        }

        // La base admite nombres repetidos; aquí solo se evita registrar dos veces al mismo proveedor por descuido.
        if (await db.Suppliers.AnyAsync(other => other.Id != supplier.Id && other.Name == name, cancellationToken))
        {
            return Conflict("supplier_name_exists", "Ya existe un proveedor con ese nombre.");
        }

        if (id is null)
        {
            db.Suppliers.Add(supplier);
        }

        supplier.Name = name;
        supplier.LeadTimeDays = request.LeadTimeDays;
        supplier.IsActive = request.IsActive ?? supplier.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return new SupplierResponse(supplier.Id, supplier.Name, supplier.LeadTimeDays, supplier.IsActive);
    }

    public async Task<Outcome<UnitResponse>> SaveUnitAsync(string? code, UnitRequest request, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var newCode = code is null ? errors.Required("code", request.Code, CatalogLimits.UnitCode) : code;
        if (code is not null && request.Code is not null)
        {
            errors["code"] = "El código de una unidad no se puede cambiar.";
        }

        var name = errors.Required("name", request.Name, CatalogLimits.UnitName);
        var symbol = errors.Required("symbol", request.Symbol, CatalogLimits.UnitSymbol);
        if (request.AllowsFractions is null)
        {
            errors["allowsFractions"] = "Es obligatorio.";
        }

        if (errors.Count > 0)
        {
            return errors.ToProblem("invalid_unit", "Hay datos de la unidad que corregir.");
        }

        var unit = await db.Units.SingleOrDefaultAsync(candidate => candidate.Code == newCode, cancellationToken);
        if (code is null && unit is not null)
        {
            return Conflict("unit_code_exists", "Ya existe una unidad con ese código.");
        }

        if (code is not null && unit is null)
        {
            return NotFound("unit_not_found", "La unidad de medida no existe.");
        }

        var allowsFractions = request.AllowsFractions!.Value;
        if (unit is null)
        {
            unit = new UnitOfMeasure { Code = newCode, Name = name, Symbol = symbol };
            db.Units.Add(unit);
        }
        else if (unit.AllowsFractions && !allowsFractions
            && await db.StockMovements.AnyAsync(movement => movement.Product!.UnitCode == unit.Code && movement.Quantity % 1 != 0, cancellationToken))
        {
            return Conflict("unit_has_fractions", "Hay movimientos con decimales en esta unidad: debe seguir admitiéndolos.");
        }
        else if (unit.AllowsFractions && !allowsFractions
            && await db.StockAdjustmentLines.AnyAsync(
                line => line.UnitCode == unit.Code && StockAdjustment.Open.Contains(line.StockAdjustment!.Status) && (line.CorrectedQuantity % 1 != 0 || line.Difference % 1 != 0),
                cancellationToken))
        {
            return Conflict("unit_has_fractions", "Hay solicitudes de inventario sin resolver con decimales en esta unidad: debe seguir admitiéndolos.");
        }

        unit.Name = name;
        unit.Symbol = symbol;
        unit.AllowsFractions = allowsFractions;
        await db.SaveChangesAsync(cancellationToken);
        return new UnitResponse(unit.Code, unit.Name, unit.Symbol, unit.AllowsFractions);
    }

    private static ProblemHttpResult NotFound(string code, string title) => ApiProblems.Create(StatusCodes.Status404NotFound, code, title);

    private static ProblemHttpResult Conflict(string code, string title) => ApiProblems.Create(StatusCodes.Status409Conflict, code, title);
}
