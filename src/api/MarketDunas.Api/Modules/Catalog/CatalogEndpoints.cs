using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Catalog;

public static class CatalogEndpoints
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 200;

    public static IServiceCollection AddCatalogModule(this IServiceCollection services) => services.AddScoped<ProductService>();

    public static void MapCatalogEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/inventory/catalog", GetInventoryCatalogAsync);
        routes.MapGet("/categories", GetCategoriesAsync);
        routes.MapGet("/suppliers", GetSuppliersAsync);
        routes.MapGet("/units", GetUnitsAsync);

        var products = routes.MapGroup("/products");
        products.MapGet("/", GetProductsAsync);
        products.MapGet("/{id:int}", GetProductAsync);
        products.MapPost("/", async (ProductRequest request, ProductService service, CancellationToken cancellationToken) =>
        {
            var result = await service.CreateAsync(request, cancellationToken);
            return result.Product is { } product
                ? TypedResults.Created($"/api/v1/products/{product.Id}", ProductResponse.From(product))
                : (IResult)result.Problem!;
        });
        products.MapPut("/{id:int}", async (int id, ProductRequest request, ProductService service, CancellationToken cancellationToken) =>
            ToOk(await service.UpdateAsync(id, request, cancellationToken)));
        products.MapPost("/{id:int}/deactivate", async (int id, ProductVersionRequest request, ProductService service, CancellationToken cancellationToken) =>
            ToOk(await service.SetActiveAsync(id, request, isActive: false, cancellationToken)));
        products.MapPost("/{id:int}/activate", async (int id, ProductVersionRequest request, ProductService service, CancellationToken cancellationToken) =>
            ToOk(await service.SetActiveAsync(id, request, isActive: true, cancellationToken)));
    }

    private static IResult ToOk(ProductResult result) =>
        result.Product is { } product ? TypedResults.Ok(ProductResponse.From(product)) : result.Problem!;

    /// <summary>
    /// Catálogo de productos activos para la pantalla de inventario. <c>stock</c> va vacío porque no hay existencias
    /// registradas (D11): el frontend muestra «Sin dato», que es distinto de cero.
    /// </summary>
    private static async Task<Ok<InventoryCatalogResponse>> GetInventoryCatalogAsync(MarketDunasDbContext db, CancellationToken cancellationToken)
    {
        // Los productos se leen primero: una referencia creada mientras tanto aparecerá en las listas posteriores.
        var products = await db.Products.AsNoTracking().Where(product => product.IsActive)
            .OrderBy(product => product.Name).ThenBy(product => product.Id).ToListAsync(cancellationToken);

        return TypedResults.Ok(new InventoryCatalogResponse(
            await UnitsQuery(db).ToListAsync(cancellationToken),
            await CategoriesQuery(db).ToListAsync(cancellationToken),
            await db.Suppliers.OrderBy(supplier => supplier.Name).ThenBy(supplier => supplier.Id)
                .Select(supplier => new CatalogSupplierResponse(supplier.Id, supplier.Name)).ToListAsync(cancellationToken),
            products.ConvertAll(product => new CatalogProductResponse(
                product.Id, product.Code, product.Name, product.Brand, product.CategoryId, product.UnitCode, product.SupplierId,
                Money.Format(product.PurchasePrice), Money.Format(product.SalePrice))),
            Stock: []));
    }

    private static async Task<IResult> GetProductsAsync(
        MarketDunasDbContext db,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = DefaultPageSize,
        string sort = "name",
        string? search = null,
        int? categoryId = null,
        int? supplierId = null,
        bool? isActive = null)
    {
        var errors = new Dictionary<string, string>();
        if (page < 1 || (long)page * pageSize > int.MaxValue)
        {
            errors["page"] = "Está fuera de rango.";
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = $"Debe estar entre 1 y {MaxPageSize}.";
        }

        var query = db.Products.AsNoTracking();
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
            return ApiProblems.Create(StatusCodes.Status400BadRequest, "invalid_query", "Hay parámetros de consulta que corregir.", errors);
        }

        IQueryable<Product> filtered = ordered.ThenBy(product => product.Id);
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Igual que la búsqueda del frontend: no distingue tildes ni mayúsculas.
            const string ignoreAccents = "Modern_Spanish_CI_AI";
            var term = search.Trim();
            filtered = filtered.Where(product =>
                EF.Functions.Collate(product.Name, ignoreAccents).Contains(term) || EF.Functions.Collate(product.Code, ignoreAccents).Contains(term));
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

        var total = await filtered.CountAsync(cancellationToken);
        var items = await filtered.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return TypedResults.Ok(new PageResponse<ProductResponse>(items.ConvertAll(ProductResponse.From), page, pageSize, total));
    }

    private static async Task<IResult> GetProductAsync(int id, MarketDunasDbContext db, CancellationToken cancellationToken) =>
        await db.Products.AsNoTracking().SingleOrDefaultAsync(product => product.Id == id, cancellationToken) is { } product
            ? TypedResults.Ok(ProductResponse.From(product))
            : ProductService.NotFound();

    private static async Task<Ok<List<CategoryResponse>>> GetCategoriesAsync(MarketDunasDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await CategoriesQuery(db).ToListAsync(cancellationToken));

    private static async Task<Ok<List<SupplierResponse>>> GetSuppliersAsync(MarketDunasDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await db.Suppliers.OrderBy(supplier => supplier.Name).ThenBy(supplier => supplier.Id)
            .Select(supplier => new SupplierResponse(supplier.Id, supplier.Name, supplier.LeadTimeDays, supplier.IsActive))
            .ToListAsync(cancellationToken));

    private static async Task<Ok<List<UnitResponse>>> GetUnitsAsync(MarketDunasDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await UnitsQuery(db).ToListAsync(cancellationToken));

    private static IQueryable<UnitResponse> UnitsQuery(MarketDunasDbContext db) =>
        db.Units.OrderBy(unit => unit.Name).ThenBy(unit => unit.Code)
            .Select(unit => new UnitResponse(unit.Code, unit.Name, unit.Symbol, unit.AllowsFractions));

    private static IQueryable<CategoryResponse> CategoriesQuery(MarketDunasDbContext db) =>
        db.Categories.OrderBy(category => category.Name).Select(category => new CategoryResponse(category.Id, category.Name));
}
