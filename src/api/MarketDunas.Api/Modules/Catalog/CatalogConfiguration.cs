using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarketDunas.Api.Modules.Catalog;

/// <summary>
/// Longitudes de columnas. Código (30), nombre (150) y símbolo (12) repiten los límites propuestos en el frontend
/// (<c>domain/provisional.ts</c>); el resto son valores técnicos. Ninguna es una regla de negocio aprobada.
/// </summary>
public static class CatalogLimits
{
    /// <summary>Para buscar sin distinguir tildes ni mayúsculas.</summary>
    public const string SearchCollation = "Modern_Spanish_CI_AI";
    public const int ProductCode = 30;
    public const int ProductName = 150;
    public const int Brand = 100;
    public const int Presentation = 60;
    public const int CategoryName = 100;
    public const int SupplierName = 150;
    public const int UnitCode = 20;
    public const int UnitName = 50;
    public const int UnitSymbol = 12;
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public const string UniqueCodeIndex = "UQ_Product_Code";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Product", table =>
        {
            table.HasCheckConstraint("CK_Product_PurchasePrice", "[PurchasePrice] >= 0");
            table.HasCheckConstraint("CK_Product_SalePrice", "[SalePrice] >= 0");
        });

        // Intercalación explícita: el código es único sin distinguir mayúsculas, sea cual sea la del servidor.
        builder.Property(product => product.Code).HasMaxLength(CatalogLimits.ProductCode).UseCollation("Modern_Spanish_CI_AS");
        builder.Property(product => product.Name).HasMaxLength(CatalogLimits.ProductName);
        builder.Property(product => product.Brand).HasMaxLength(CatalogLimits.Brand);
        builder.Property(product => product.Presentation).HasMaxLength(CatalogLimits.Presentation);
        builder.Property(product => product.PurchasePrice).HasPrecision(18, 2);
        builder.Property(product => product.SalePrice).HasPrecision(18, 2);
        builder.Property(product => product.Version).IsRowVersion();
        builder.HasIndex(product => product.Code).IsUnique().HasDatabaseName(UniqueCodeIndex);

        builder.HasOne(product => product.Category).WithMany().HasForeignKey(product => product.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(product => product.Supplier).WithMany().HasForeignKey(product => product.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(product => product.Unit).WithMany().HasForeignKey(product => product.UnitCode).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductBarcodeConfiguration : IEntityTypeConfiguration<ProductBarcode>
{
    public const string UniqueCodeIndex = "UQ_ProductBarcode_Code";

    public void Configure(EntityTypeBuilder<ProductBarcode> builder)
    {
        builder.ToTable("ProductBarcode", table => table.HasCheckConstraint("CK_ProductBarcode_Code", "[Code] <> ''"));
        builder.Property(barcode => barcode.Code).HasMaxLength(Barcode.MaxLength).UseCollation("Modern_Spanish_CI_AS");
        builder.HasIndex(barcode => barcode.Code).IsUnique().HasDatabaseName(UniqueCodeIndex);
        builder.HasOne<Product>().WithMany(product => product.Barcodes).HasForeignKey(barcode => barcode.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public const string UniqueNameIndex = "UQ_Category_Name";

    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Category");
        builder.Property(category => category.Name).HasMaxLength(CatalogLimits.CategoryName);
        builder.HasIndex(category => category.Name).IsUnique().HasDatabaseName(UniqueNameIndex);
    }
}

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("Supplier", table => table.HasCheckConstraint("CK_Supplier_LeadTimeDays", "[LeadTimeDays] >= 0"));
        builder.Property(supplier => supplier.Name).HasMaxLength(CatalogLimits.SupplierName);
    }
}

public sealed class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
    {
        builder.ToTable("UnitOfMeasure");
        builder.HasKey(unit => unit.Code);
        builder.Property(unit => unit.Code).HasMaxLength(CatalogLimits.UnitCode);
        builder.Property(unit => unit.Name).HasMaxLength(CatalogLimits.UnitName);
        builder.Property(unit => unit.Symbol).HasMaxLength(CatalogLimits.UnitSymbol);
    }
}
