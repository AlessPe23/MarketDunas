using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarketDunas.Api.Modules.Inventory;

public sealed class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public void Configure(EntityTypeBuilder<StockBalance> builder)
    {
        builder.ToTable("StockBalance", table => table.HasCheckConstraint("CK_StockBalance_Quantity", "[Quantity] >= 0"));
        builder.HasKey(balance => balance.ProductId);
        builder.Property(balance => balance.ProductId).ValueGeneratedNever();
        builder.Property(balance => balance.Quantity).HasPrecision(18, 3);
        builder.HasOne(balance => balance.Product).WithOne().HasForeignKey<StockBalance>(balance => balance.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("StockMovement", table =>
        {
            table.HasCheckConstraint("CK_StockMovement_Source", "[Type] = 'recepcion' AND [GoodsReceiptLineId] IS NOT NULL AND [Quantity] > 0");
            table.HasCheckConstraint("CK_StockMovement_Balance", "[BalanceAfter] >= 0");
        });
        builder.Property(movement => movement.Type).HasMaxLength(20).IsUnicode(false);
        builder.Property(movement => movement.Quantity).HasPrecision(18, 3);
        builder.Property(movement => movement.BalanceAfter).HasPrecision(18, 3);
        builder.HasIndex(movement => movement.GoodsReceiptLineId).IsUnique().HasDatabaseName("UX_StockMovement_ReceiptLine").HasFilter("[GoodsReceiptLineId] IS NOT NULL");
        builder.HasIndex(movement => new { movement.ProductId, movement.Id }).HasDatabaseName("IX_StockMovement_Product");

        builder.HasOne(movement => movement.Product).WithMany().HasForeignKey(movement => movement.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(movement => movement.User).WithMany().HasForeignKey(movement => movement.UserId).OnDelete(DeleteBehavior.Restrict);
        // La clave incluye el producto: un movimiento no puede apuntar a la línea de otro producto.
        builder.HasOne(movement => movement.GoodsReceiptLine).WithMany()
            .HasForeignKey(movement => new { movement.GoodsReceiptLineId, movement.ProductId })
            .HasPrincipalKey(line => new { line.Id, line.ProductId })
            .HasConstraintName("FK_StockMovement_ReceiptLine").OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public const string UniqueRequestIndex = "UQ_GoodsReceipt_ClientRequest";
    public const int DocumentReferenceLength = 50;

    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("GoodsReceipt");
        builder.Property(receipt => receipt.DocumentReference).HasMaxLength(DocumentReferenceLength);
        builder.HasIndex(receipt => receipt.ClientRequestId).IsUnique().HasDatabaseName(UniqueRequestIndex);
        builder.HasIndex(receipt => receipt.ReceivedAt);
        builder.HasOne(receipt => receipt.Supplier).WithMany().HasForeignKey(receipt => receipt.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(receipt => receipt.User).WithMany().HasForeignKey(receipt => receipt.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> builder)
    {
        builder.ToTable("GoodsReceiptLine", table => table.HasCheckConstraint("CK_GoodsReceiptLine_Quantity", "[Quantity] > 0"));
        builder.Property(line => line.Quantity).HasPrecision(18, 3);
        builder.HasAlternateKey(line => new { line.Id, line.ProductId }).HasName("UQ_GoodsReceiptLine_Id_Product");
        builder.HasIndex(line => new { line.GoodsReceiptId, line.ProductId }).IsUnique().HasDatabaseName("UQ_GoodsReceiptLine_Receipt_Product");
        builder.HasOne(line => line.GoodsReceipt).WithMany(receipt => receipt.Lines).HasForeignKey(line => line.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(line => line.Product).WithMany().HasForeignKey(line => line.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
