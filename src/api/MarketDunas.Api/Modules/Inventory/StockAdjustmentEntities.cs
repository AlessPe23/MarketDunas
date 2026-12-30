using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarketDunas.Api.Modules.Inventory;

/// <summary>
/// Solicitud de carga inicial o de ajuste (D11). La presenta el encargado y la autoriza otra cuenta. Autorizar la ejecuta
/// en la misma transacción; rechazarla no cambia nada.
/// </summary>
public sealed class StockAdjustment
{
    public const string InitialLoad = "carga_inicial";
    public const string CountDifference = "diferencia_conteo";
    public const string Shrinkage = "merma";
    public const string Damage = "deterioro";
    public const string EntryError = "error_registro";

    public const string Draft = "borrador";
    public const string Pending = "pendiente";
    public const string Executed = "ejecutada";
    public const string Rejected = "rechazada";
    public const string Discarded = "descartada";

    public static readonly string[] Reasons = [InitialLoad, CountDifference, Shrinkage, Damage, EntryError];
    public static readonly string[] Statuses = [Draft, Pending, Executed, Rejected, Discarded];

    /// <summary>Operaciones que fijan la existencia con un conteo físico.</summary>
    public static readonly string[] Counts = [InitialLoad, CountDifference];

    /// <summary>Estados en los que todavía puede ejecutarse.</summary>
    public static readonly string[] Open = [Draft, Pending];

    public long Id { get; set; }
    public required string Reason { get; set; }
    public required string Status { get; set; }
    public string? DocumentReference { get; set; }
    public string? Notes { get; set; }
    public int RequestedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RequestedAt { get; set; }
    public int? DecidedByUserId { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public DateTime? ExecutedAt { get; set; }
    public Guid ClientRequestId { get; set; }
    public byte[] Version { get; set; } = [];
    public User? RequestedBy { get; set; }
    public User? DecidedBy { get; set; }
    public ICollection<StockAdjustmentLine> Lines { get; } = [];
}

/// <summary>
/// Un producto de la solicitud. Las tres cantidades significan siempre lo mismo: saldo registrado al anotar, saldo que
/// quedaría y diferencia que se suma. La cantidad perdida o la correcta de un movimiento nunca se guardan como saldo.
/// </summary>
public sealed class StockAdjustmentLine
{
    public long Id { get; set; }
    public long StockAdjustmentId { get; set; }
    public int ProductId { get; set; }

    /// <summary>Unidad en la que se anotó la cantidad.</summary>
    public required string UnitCode { get; set; }

    /// <summary>Saldo del sistema al anotar; nulo si el producto estaba «Sin dato».</summary>
    public decimal? RegisteredQuantity { get; set; }

    public decimal CorrectedQuantity { get; set; }

    /// <summary>La calcula SQL Server. Es la cantidad del movimiento.</summary>
    public decimal Difference { get; private set; }

    /// <summary>Cuándo se contó o se halló la pérdida, según el encargado.</summary>
    public DateTime ObservedAt { get; set; }

    public DateTime RecordedAt { get; set; }
    public long? LastMovementId { get; set; }
    public long? CorrectedMovementId { get; set; }

    /// <summary>Cantidad que debió registrar el movimiento equivocado, con su signo.</summary>
    public decimal? CorrectMovementQuantity { get; set; }

    public StockAdjustment? StockAdjustment { get; set; }
    public Product? Product { get; set; }
    public StockMovement? CorrectedMovement { get; set; }
    public StockMovement? Movement { get; set; }
}

public sealed class StockAdjustmentConfiguration : IEntityTypeConfiguration<StockAdjustment>
{
    public const string UniqueRequestIndex = "UQ_StockAdjustment_ClientRequest";
    public const int DocumentReferenceLength = 50;
    public const int NoteLength = 500;

    public void Configure(EntityTypeBuilder<StockAdjustment> builder)
    {
        builder.ToTable("StockAdjustment", table =>
        {
            table.HasCheckConstraint("CK_StockAdjustment_Reason", "[Reason] IN ('carga_inicial','diferencia_conteo','merma','deterioro','error_registro')");
            table.HasCheckConstraint("CK_StockAdjustment_Status", """
                ([Status] IN ('borrador','descartada') AND [RequestedAt] IS NULL AND [DecidedByUserId] IS NULL AND [DecidedAt] IS NULL AND [DecisionNote] IS NULL AND [ExecutedAt] IS NULL)
                OR ([Status] = 'pendiente' AND [RequestedAt] IS NOT NULL AND [DecidedByUserId] IS NULL AND [DecidedAt] IS NULL AND [DecisionNote] IS NULL AND [ExecutedAt] IS NULL)
                OR ([Status] = 'rechazada' AND [RequestedAt] IS NOT NULL AND [DecidedByUserId] IS NOT NULL AND [DecidedAt] IS NOT NULL AND [DecisionNote] IS NOT NULL AND LEN(LTRIM([DecisionNote])) > 0 AND [ExecutedAt] IS NULL)
                OR ([Status] = 'ejecutada' AND [RequestedAt] IS NOT NULL AND [DecidedByUserId] IS NOT NULL AND [DecidedAt] IS NOT NULL AND [ExecutedAt] IS NOT NULL)
                """);
            table.HasCheckConstraint("CK_StockAdjustment_Separation", "[DecidedByUserId] IS NULL OR [DecidedByUserId] <> [RequestedByUserId]");
            table.HasCheckConstraint("CK_StockAdjustment_Dates", "([RequestedAt] IS NULL OR [RequestedAt] >= [CreatedAt]) AND ([DecidedAt] IS NULL OR [DecidedAt] >= [RequestedAt]) AND ([ExecutedAt] IS NULL OR [ExecutedAt] >= [DecidedAt])");
            table.HasCheckConstraint("CK_StockAdjustment_InitialDocument", "[Reason] <> 'carga_inicial' OR ([DocumentReference] IS NOT NULL AND LEN(LTRIM([DocumentReference])) > 0)");
            table.HasCheckConstraint("CK_StockAdjustment_LossNotes", "[Reason] NOT IN ('merma','deterioro') OR ([Notes] IS NOT NULL AND LEN(LTRIM([Notes])) > 0)");
            table.HasTrigger("TR_StockAdjustment_Flow");
        });
        builder.Property(adjustment => adjustment.Reason).HasMaxLength(20).IsUnicode(false);
        builder.Property(adjustment => adjustment.Status).HasMaxLength(20).IsUnicode(false);
        builder.Property(adjustment => adjustment.DocumentReference).HasMaxLength(DocumentReferenceLength);
        builder.Property(adjustment => adjustment.Notes).HasMaxLength(NoteLength);
        builder.Property(adjustment => adjustment.DecisionNote).HasMaxLength(NoteLength);
        builder.Property(adjustment => adjustment.Version).IsRowVersion();
        builder.HasIndex(adjustment => adjustment.ClientRequestId).IsUnique().HasDatabaseName(UniqueRequestIndex);
        builder.HasIndex(adjustment => new { adjustment.Status, adjustment.RequestedAt }).HasDatabaseName("IX_StockAdjustment_Status");
        builder.HasOne(adjustment => adjustment.RequestedBy).WithMany().HasForeignKey(adjustment => adjustment.RequestedByUserId)
            .HasConstraintName("FK_StockAdjustment_RequestedBy").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(adjustment => adjustment.DecidedBy).WithMany().HasForeignKey(adjustment => adjustment.DecidedByUserId)
            .HasConstraintName("FK_StockAdjustment_DecidedBy").OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockAdjustmentLineConfiguration : IEntityTypeConfiguration<StockAdjustmentLine>
{
    public void Configure(EntityTypeBuilder<StockAdjustmentLine> builder)
    {
        builder.ToTable("StockAdjustmentLine", table =>
        {
            table.HasCheckConstraint("CK_StockAdjustmentLine_Quantity", "[CorrectedQuantity] >= 0 AND ([RegisteredQuantity] IS NULL OR [RegisteredQuantity] >= 0)");
            table.HasCheckConstraint("CK_StockAdjustmentLine_Observed", "[ObservedAt] <= [RecordedAt]");
            table.HasCheckConstraint("CK_StockAdjustmentLine_Correction", "([CorrectedMovementId] IS NULL AND [CorrectMovementQuantity] IS NULL) OR ([CorrectedMovementId] IS NOT NULL AND [CorrectMovementQuantity] IS NOT NULL)");
            table.HasTrigger("TR_StockAdjustmentLine_Frozen");
        });
        builder.Property(line => line.UnitCode).HasMaxLength(CatalogLimits.UnitCode);
        builder.Property(line => line.RegisteredQuantity).HasPrecision(18, 3);
        builder.Property(line => line.CorrectedQuantity).HasPrecision(18, 3);
        builder.Property(line => line.CorrectMovementQuantity).HasPrecision(18, 3);
        builder.Property(line => line.Difference).HasPrecision(18, 3)
            .HasComputedColumnSql("CONVERT(decimal(18,3), [CorrectedQuantity] - ISNULL([RegisteredQuantity], 0))", stored: true);
        builder.HasAlternateKey(line => new { line.Id, line.ProductId }).HasName("UQ_StockAdjustmentLine_Id_Product");
        builder.HasIndex(line => new { line.StockAdjustmentId, line.ProductId }).IsUnique().HasDatabaseName("UQ_StockAdjustmentLine_Adjustment_Product");
        builder.HasIndex(line => line.ProductId).HasDatabaseName("IX_StockAdjustmentLine_Product");
        builder.HasOne(line => line.StockAdjustment).WithMany(adjustment => adjustment.Lines).HasForeignKey(line => line.StockAdjustmentId)
            .HasConstraintName("FK_StockAdjustmentLine_Adjustment").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(line => line.Product).WithMany().HasForeignKey(line => line.ProductId)
            .HasConstraintName("FK_StockAdjustmentLine_Product").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(line => line.UnitCode)
            .HasConstraintName("FK_StockAdjustmentLine_Unit").OnDelete(DeleteBehavior.Restrict);
        // Con el producto en la clave, una línea no puede señalar el movimiento de otro producto.
        builder.HasOne<StockMovement>().WithMany().HasForeignKey(line => new { line.LastMovementId, line.ProductId })
            .HasPrincipalKey(movement => new { movement.Id, movement.ProductId }).HasConstraintName("FK_StockAdjustmentLine_LastMovement").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(line => line.CorrectedMovement).WithMany().HasForeignKey(line => new { line.CorrectedMovementId, line.ProductId })
            .HasPrincipalKey(movement => new { movement.Id, movement.ProductId }).HasConstraintName("FK_StockAdjustmentLine_CorrectedMovement").OnDelete(DeleteBehavior.Restrict);
    }
}
