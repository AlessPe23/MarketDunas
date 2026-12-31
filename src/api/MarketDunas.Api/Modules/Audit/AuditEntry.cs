using MarketDunas.Api.Modules.Access;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarketDunas.Api.Modules.Audit;

/// <summary>Dato que cambió, como texto. En una alta <c>From</c> es nulo. De una contraseña solo consta que cambió.</summary>
public sealed record AuditChange(string Field, string? From, string? To);

/// <summary>Registro inalterable de quién cambió qué y cuándo. Se escribe en la misma transacción que el cambio.</summary>
public sealed class AuditEntry
{
    public const string Created = "creado";
    public const string Modified = "modificado";
    public const string Imported = "importado";

    public const string Product = "producto";
    public const string Import = "importacion";
    public const string User = "usuario";
    public const string Role = "rol";

    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }

    /// <summary>Nulo solo cuando todavía no hay sesión: la creación de la primera cuenta.</summary>
    public int? UserId { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }

    /// <summary>Identificador del producto, la cuenta o el rol; nulo en una importación.</summary>
    public int? EntityId { get; set; }

    /// <summary>Nombre del elemento cuando ocurrió el cambio.</summary>
    public required string EntityLabel { get; set; }

    /// <summary>Lista JSON de <see cref="AuditChange"/>.</summary>
    public required string Changes { get; set; }

    /// <summary>Importación que originó el cambio.</summary>
    public long? ParentId { get; set; }

    public User? By { get; set; }
    public AuditEntry? Parent { get; set; }
}

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public const int LabelLength = 260;

    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntry", table =>
        {
            table.HasCheckConstraint("CK_AuditEntry_Action", "[Action] IN ('creado','modificado','importado')");
            table.HasCheckConstraint("CK_AuditEntry_EntityType", "[EntityType] IN ('producto','importacion','usuario','rol')");
            table.HasCheckConstraint("CK_AuditEntry_Changes", "ISJSON([Changes]) = 1");
            table.HasTrigger("TR_AuditEntry_Immutable");
        });
        builder.Property(entry => entry.Action).HasMaxLength(20).IsUnicode(false);
        builder.Property(entry => entry.EntityType).HasMaxLength(20).IsUnicode(false);
        builder.Property(entry => entry.EntityLabel).HasMaxLength(LabelLength);
        builder.HasIndex(entry => new { entry.EntityType, entry.EntityId, entry.Id }).HasDatabaseName("IX_AuditEntry_Entity");
        builder.HasIndex(entry => entry.OccurredAt).HasDatabaseName("IX_AuditEntry_OccurredAt");
        builder.HasOne(entry => entry.By).WithMany().HasForeignKey(entry => entry.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entry => entry.Parent).WithMany().HasForeignKey(entry => entry.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}
