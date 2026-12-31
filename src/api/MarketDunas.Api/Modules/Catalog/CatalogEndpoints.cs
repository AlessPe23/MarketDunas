using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Inventory;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Catalog;

public static class CatalogEndpoints
{
    public static IServiceCollection AddCatalogModule(this IServiceCollection services) => services.AddScoped<ProductService>().AddScoped<ReferenceService>();

    public static void MapCatalogEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/inventory/catalog", GetInventoryCatalogAsync);
        routes.MapGet("/categories", GetCategoriesAsync);
        routes.MapGet("/suppliers", GetSuppliersAsync);
        routes.MapGet("/units", GetUnitsAsync);
        routes.MapGet("/products", GetProductsAsync);
        routes.MapGet("/products/{id:int}", GetProductAsync);

        var manage = routes.MapGroup("").RequireAuthorization(AccessPermissions.ManageCatalog);
        manage.MapPost("/products", async (ProductRequest request, ProductService service, CancellationToken cancellationToken) =>
            (await service.CreateAsync(request, cancellationToken)).Map(ProductResponse.From).ToCreated(product => $"/api/v1/products/{product.Id}"));
        manage.MapPut("/products/{id:int}", async (int id, ProductRequest request, ProductService service, CancellationToken cancellationToken) =>
            (await service.UpdateAsync(id, request, cancellationToken)).Map(ProductResponse.From).ToOk());
        manage.MapPost("/products/{id:int}/deactivate", async (int id, ProductVersionRequest request, ProductService service, CancellationToken cancellationToken) =>
            (await service.SetActiveAsync(id, request, isActive: false, cancellationToken)).Map(ProductResponse.From).ToOk());
        manage.MapPost("/products/{id:int}/activate", async (int id, ProductVersionRequest request, ProductService service, CancellationToken cancellationToken) =>
            (await service.SetActiveAsync(id, request, isActive: true, cancellationToken)).Map(ProductResponse.From).ToOk());

        manage.MapPost("/categories", async (CategoryRequest request, ReferenceService service, CancellationToken cancellationToken) =>
            (await service.SaveCategoryAsync(null, request, cancellationToken)).ToCreated(category => $"/api/v1/categories/{category.Id}"));
        manage.MapPut("/categories/{id:int}", async (int id, CategoryRequest request, ReferenceService service, CancellationToken cancellationToken) =>
            (await service.SaveCategoryAsync(id, request, cancellationToken)).ToOk());
        manage.MapPost("/suppliers", async (SupplierRequest request, ReferenceService service, CancellationToken cancellationToken) =>
            (await service.SaveSupplierAsync(null, request, cancellationToken)).ToCreated(supplier => $"/api/v1/suppliers/{supplier.Id}"));
        manage.MapPut("/suppliers/{id:int}", async (int id, SupplierRequest request, ReferenceService service, CancellationToken cancellationToken) =>
            (await service.SaveSupplierAsync(id, request, cancellationToken)).ToOk());
        manage.MapPost("/units", async (UnitRequest request, ReferenceService service, CancellationToken cancellationToken) =>
            (await service.SaveUnitAsync(null, request, cancellationToken)).ToCreated(unit => $"/api/v1/units/{Uri.EscapeDataString(unit.Code)}"));
        manage.MapPut("/units/{code}", async (string code, UnitRequest request, ReferenceService service, CancellationToken cancellationToken) =>
            (await service.SaveUnitAsync(code, request, cancellationToken)).ToOk());
    }

    /// <summary>
    /// Productos y existencias para las pantallas de inventario y catálogo. <c>stock</c> solo incluye productos con
    /// movimientos: los demás se muestran «Sin dato», que es distinto de cero.
    /// </summary>
    private static async Task<Ok<InventoryCatalogResponse>> GetInventoryCatalogAsync(MarketDunasDbContext db, CancellationToken cancellationToken, bool includeInactive = false)
    {
        // Las existencias se leen antes que los productos, y estos antes que las listas: así todo lo citado está presente.
        var stock = await db.StockBalances.AsNoTracking().Where(balance => includeInactive || balance.Product!.IsActive)
            .OrderBy(balance => balance.ProductId).ToListAsync(cancellationToken);
        var products = await db.Products.AsNoTracking().Include(product => product.Barcodes).Where(product => includeInactive || product.IsActive)
            .OrderBy(product => product.Name).ThenBy(product => product.Id).ToListAsync(cancellationToken);
        var ids = products.Select(product => product.Id).ToHashSet();

        return TypedResults.Ok(new InventoryCatalogResponse(
            await UnitsQuery(db).ToListAsync(cancellationToken),
            await CategoriesQuery(db).ToListAsync(cancellationToken),
            await SuppliersQuery(db).ToListAsync(cancellationToken),
            products.ConvertAll(ProductResponse.From),
            [.. stock.Where(balance => ids.Contains(balance.ProductId))
                .Select(balance => new CatalogStockResponse(balance.ProductId, Quantity.Format(balance.Quantity), balance.UpdatedAt))]));
    }

    private static async Task<IResult> GetProductsAsync(
        MarketDunasDbContext db,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = Paging.DefaultPageSize,
        string sort = "name",
        string? search = null,
        int? categoryId = null,
        int? supplierId = null,
        bool? isActive = null)
    {
        var errors = Paging.Validate(page, pageSize);
        IQueryable<Product> query = db.Products.AsNoTracking().Include(product => product.Barcodes);
        IOrderedQueryable<Product>? ordered = sort switch
        {
            "name" => query.OrderBy(product => product.Name),
            "-name" => query.OrderByDescending(product => product.Name),
            "code" => query.OrderBy(product => product.Code),
            "-code" => query.OrderByDescending(product => product.Code),
            _ => null,
        };
        if (ordered is null)
        {
            errors["sort"] = "Usa name, -name, code o -code.";
        }

        if (ordered is null || errors.Count > 0)
        {
            return errors.ToQueryProblem();
        }

        IQueryable<Product> filtered = ordered.ThenBy(product => product.Id);
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Igual que la búsqueda del frontend: no distingue tildes ni mayúsculas.
            const string ignoreAccents = CatalogLimits.SearchCollation;
            var term = search.Trim();
            filtered = filtered.Where(product =>
                EF.Functions.Collate(product.Name, ignoreAccents).Contains(term) || EF.Functions.Collate(product.Code, ignoreAccents).Contains(term)
                || product.Barcodes.Any(barcode => barcode.Code.Contains(term)));
        }

        if (categoryId is not null)
        {
            filtered = filtered.Where(product => product.CategoryId == categoryId);
        }

        if (supplierId is not null)
        {
            filtered = filtered.Where(product => product.SupplierId == supplierId);
        }

        if (isActive is not null)
        {
            filtered = filtered.Where(product => product.IsActive == isActive);
        }

        return await filtered.PageAsync(page, pageSize, async (rows, token) => (await rows.ToListAsync(token)).ConvertAll(ProductResponse.From), cancellationToken);
    }

    private static async Task<IResult> GetProductAsync(int id, MarketDunasDbContext db, CancellationToken cancellationToken) =>
        await db.Products.AsNoTracking().Include(product => product.Barcodes).SingleOrDefaultAsync(product => product.Id == id, cancellationToken) is { } product
            ? TypedResults.Ok(ProductResponse.From(product))
            : ProductService.NotFound();

    private static async Task<Ok<List<CategoryResponse>>> GetCategoriesAsync(MarketDunasDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await CategoriesQuery(db).ToListAsync(cancellationToken));

    private static async Task<Ok<List<SupplierResponse>>> GetSuppliersAsync(MarketDunasDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await SuppliersQuery(db).ToListAsync(cancellationToken));

    private static async Task<Ok<List<UnitResponse>>> GetUnitsAsync(MarketDunasDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await UnitsQuery(db).ToListAsync(cancellationToken));

    private static IQueryable<UnitResponse> UnitsQuery(MarketDunasDbContext db) =>
        db.Units.OrderBy(unit => unit.Name).ThenBy(unit => unit.Code)
            .Select(unit => new UnitResponse(unit.Code, unit.Name, unit.Symbol, unit.AllowsFractions));

    private static IQueryable<SupplierResponse> SuppliersQuery(MarketDunasDbContext db) =>
        db.Suppliers.OrderBy(supplier => supplier.Name).ThenBy(supplier => supplier.Id)
            .Select(supplier => new SupplierResponse(supplier.Id, supplier.Name, supplier.LeadTimeDays, supplier.IsActive));

    private static IQueryable<CategoryResponse> CategoriesQuery(MarketDunasDbContext db) =>
        db.Categories.OrderBy(category => category.Name).Select(category => new CategoryResponse(category.Id, category.Name));
}
