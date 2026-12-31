namespace MarketDunas.Api.Modules.Catalog;

// Contrato JSON del catálogo (camelCase). Los importes viajan como texto decimal ("12.50"), nunca como número.

/// <summary>
/// Alta y edición. En la edición se reemplazan todos los datos y <c>version</c> es obligatoria. <c>barcodes</c> es la lista
/// completa de códigos de barras; si no se envía, se conservan los que tenga.
/// </summary>
public sealed record ProductRequest(
    string? Code,
    string? Name,
    string? Brand,
    string? Presentation,
    int? CategoryId,
    string? UnitCode,
    int? SupplierId,
    string? PurchasePrice,
    string? SalePrice,
    string? Version,
    IReadOnlyList<string?>? Barcodes = null);

public sealed record ProductVersionRequest(string? Version);

public sealed record ProductResponse(
    int Id,
    string Code,
    IReadOnlyList<string> Barcodes,
    string Name,
    string? Brand,
    string? Presentation,
    int? CategoryId,
    string UnitCode,
    int? SupplierId,
    string? PurchasePrice,
    string? SalePrice,
    bool IsActive,
    string Version)
{
    /// <summary>El producto debe traer cargados sus códigos de barras.</summary>
    public static ProductResponse From(Product product) => new(
        product.Id, product.Code, [.. product.Barcodes.OrderBy(barcode => barcode.Id).Select(barcode => barcode.Code)], product.Name, product.Brand, product.Presentation, product.CategoryId, product.UnitCode, product.SupplierId,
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
    IReadOnlyList<SupplierResponse> Suppliers,
    IReadOnlyList<ProductResponse> Products,
    IReadOnlyList<CatalogStockResponse> Stock);

/// <summary>Existencia de un producto con movimientos. Un producto que no figura no tiene existencia registrada, que es distinto de cero.</summary>
public sealed record CatalogStockResponse(int ProductId, string Quantity, DateTime UpdatedAt);

public sealed record CategoryRequest(string? Name);

public sealed record SupplierRequest(string? Name, int? LeadTimeDays, bool? IsActive);

/// <summary><c>code</c> solo se envía al crear: identifica a la unidad y no cambia.</summary>
public sealed record UnitRequest(string? Code, string? Name, string? Symbol, bool? AllowsFractions);
