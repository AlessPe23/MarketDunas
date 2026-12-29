namespace MarketDunas.Api.Modules.Catalog;

// Contrato JSON del catálogo (camelCase). Los importes viajan como texto decimal ("12.50"), nunca como número.

/// <summary>Alta y edición. En la edición se reemplazan todos los datos y <c>version</c> es obligatoria.</summary>
public sealed record ProductRequest(
    string? Code,
    string? Name,
    string? Brand,
    int? CategoryId,
    string? UnitCode,
    int? SupplierId,
    string? PurchasePrice,
    string? SalePrice,
    string? Version);

public sealed record ProductVersionRequest(string? Version);

public sealed record ProductResponse(
    int Id,
    string Code,
    string Name,
    string? Brand,
    int? CategoryId,
    string UnitCode,
    int? SupplierId,
    string? PurchasePrice,
    string? SalePrice,
    bool IsActive,
    string Version)
{
    public static ProductResponse From(Product product) => new(
        product.Id, product.Code, product.Name, product.Brand, product.CategoryId, product.UnitCode, product.SupplierId,
        Money.Format(product.PurchasePrice), Money.Format(product.SalePrice), product.IsActive, Convert.ToBase64String(product.Version));
}

public sealed record PageResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed record CategoryResponse(int Id, string Name);

public sealed record SupplierResponse(int Id, string Name, int? LeadTimeDays, bool IsActive);

public sealed record UnitResponse(string Code, string Name, string Symbol, bool AllowsFractions);

/// <summary>Instantánea con la forma que lee <c>parseInventoryCatalog</c> en el frontend.</summary>
public sealed record InventoryCatalogResponse(
    IReadOnlyList<UnitResponse> Units,
    IReadOnlyList<CategoryResponse> Categories,
    IReadOnlyList<CatalogSupplierResponse> Suppliers,
    IReadOnlyList<CatalogProductResponse> Products,
    IReadOnlyList<CatalogStockResponse> Stock);

public sealed record CatalogSupplierResponse(int Id, string Name);

public sealed record CatalogProductResponse(
    int Id,
    string Code,
    string Name,
    string? Brand,
    int? CategoryId,
    string UnitCode,
    int? SupplierId,
    string? PurchasePrice,
    string? SalePrice);

/// <summary>Forma reservada. Las existencias no están implementadas (D11), por lo que la lista siempre va vacía.</summary>
public sealed record CatalogStockResponse(int ProductId, string? Quantity, string? ReferenceLevel, string UpdatedAt);
