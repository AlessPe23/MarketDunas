namespace MarketDunas.Api.Modules.Catalog;

public sealed class Product
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Brand { get; set; }

    /// <summary>Presentación comercial («Bolsa 5 kg»). Solo describe; la cantidad se mide con <see cref="UnitCode"/>.</summary>
    public string? Presentation { get; set; }
    public int? CategoryId { get; set; }
    public required string UnitCode { get; set; }
    public int? SupplierId { get; set; }
    public decimal? PurchasePrice { get; set; }
    public decimal? SalePrice { get; set; }

    // TaxCategoryCode no existe todavía: depende de D8 (IGV, afectación y redondeo).

    public bool IsActive { get; set; } = true;
    public byte[] Version { get; set; } = [];

    /// <summary>Puede no tener ninguno o tener varios: el mismo producto cambia de envase o de importador.</summary>
    public ICollection<ProductBarcode> Barcodes { get; } = [];
    public Category? Category { get; set; }
    public UnitOfMeasure? Unit { get; set; }
    public Supplier? Supplier { get; set; }
}

/// <summary>Código de barras del envase. Pertenece a un solo producto y es distinto del SKU (<see cref="Product.Code"/>).</summary>
public sealed class ProductBarcode
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public required string Code { get; set; }
}

public sealed class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public sealed class Supplier
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int? LeadTimeDays { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class UnitOfMeasure
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string Symbol { get; set; }
    public bool AllowsFractions { get; set; }
}
