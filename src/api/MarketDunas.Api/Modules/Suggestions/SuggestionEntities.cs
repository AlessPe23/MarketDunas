using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Catalog;
using MarketDunas.Api.Modules.Forecasting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarketDunas.Api.Modules.Suggestions;

public sealed class SuggestionRequest
{
    public long Id { get; set; }
    public int RequestedByUserId { get; set; }
    public DateTime RequestedAt { get; set; }
    public int? ForecastRunId { get; set; }
    public Guid ClientRequestId { get; set; }
    public User? RequestedByUser { get; set; }
    public ForecastRun? ForecastRun { get; set; }
    public ICollection<PurchaseSuggestion> Suggestions { get; } = [];
}

/// <summary>Resultado para un producto: una cantidad sugerida o el motivo por el que no la hay, nunca ambos.</summary>
public sealed class PurchaseSuggestion
{
    /// <summary>No hay pronóstico para el producto.</summary>
    public const string NoForecast = "sin_pronostico";

    /// <summary>Hay pronóstico, pero la regla para calcular la cantidad no está definida (D16).</summary>
    public const string NoRule = "regla_pendiente";

    public long Id { get; set; }
    public long SuggestionRequestId { get; set; }
    public int ProductId { get; set; }
    public long? DemandForecastId { get; set; }

    /// <summary>Existencia al solicitar; nula si el producto no tenía existencia registrada.</summary>
    public decimal? StockAtCalculation { get; set; }

    public int? LeadTimeDays { get; set; }
    public decimal? SuggestedQuantity { get; set; }
    public string? UnavailableReason { get; set; }
    public SuggestionRequest? SuggestionRequest { get; set; }
    public Product? Product { get; set; }
    public DemandForecast? DemandForecast { get; set; }
    public SuggestionDecision? Decision { get; set; }
}

/// <summary>Decisión interna del encargado. No es una orden ni se envía al proveedor.</summary>
public sealed class SuggestionDecision
{
    public const string Accepted = "aceptada";
    public const string Modified = "modificada";
    public const string Rejected = "rechazada";

    public long Id { get; set; }
    public long PurchaseSuggestionId { get; set; }
    public required string Decision { get; set; }
    public decimal? FinalQuantity { get; set; }
    public string? Note { get; set; }
    public int DecidedByUserId { get; set; }
    public DateTime DecidedAt { get; set; }
    public User? DecidedByUser { get; set; }
}

public sealed class SuggestionRequestConfiguration : IEntityTypeConfiguration<SuggestionRequest>
{
    public const string UniqueRequestIndex = "UQ_SuggestionRequest_ClientRequest";

    public void Configure(EntityTypeBuilder<SuggestionRequest> builder)
    {
        builder.ToTable("SuggestionRequest");
        builder.HasIndex(request => request.ClientRequestId).IsUnique().HasDatabaseName(UniqueRequestIndex);
        builder.HasOne(request => request.RequestedByUser).WithMany().HasForeignKey(request => request.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(request => request.ForecastRun).WithMany().HasForeignKey(request => request.ForecastRunId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PurchaseSuggestionConfiguration : IEntityTypeConfiguration<PurchaseSuggestion>
{
    public void Configure(EntityTypeBuilder<PurchaseSuggestion> builder)
    {
        builder.ToTable("PurchaseSuggestion", table =>
        {
            table.HasCheckConstraint(
                "CK_PurchaseSuggestion_Result",
                "([SuggestedQuantity] IS NOT NULL AND [SuggestedQuantity] >= 0 AND [UnavailableReason] IS NULL) OR ([SuggestedQuantity] IS NULL AND [UnavailableReason] IS NOT NULL)");
            table.HasCheckConstraint("CK_PurchaseSuggestion_Stock", "[StockAtCalculation] >= 0");
        });
        builder.Property(suggestion => suggestion.StockAtCalculation).HasPrecision(18, 3);
        builder.Property(suggestion => suggestion.SuggestedQuantity).HasPrecision(18, 3);
        builder.Property(suggestion => suggestion.UnavailableReason).HasMaxLength(30).IsUnicode(false);
        builder.HasIndex(suggestion => new { suggestion.SuggestionRequestId, suggestion.ProductId }).IsUnique().HasDatabaseName("UQ_PurchaseSuggestion_Request_Product");
        builder.HasOne(suggestion => suggestion.SuggestionRequest).WithMany(request => request.Suggestions).HasForeignKey(suggestion => suggestion.SuggestionRequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(suggestion => suggestion.Product).WithMany().HasForeignKey(suggestion => suggestion.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(suggestion => suggestion.DemandForecast).WithMany()
            .HasForeignKey(suggestion => new { suggestion.DemandForecastId, suggestion.ProductId })
            .HasPrincipalKey(forecast => new { forecast.Id, forecast.ProductId })
            .HasConstraintName("FK_PurchaseSuggestion_DemandForecast").OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SuggestionDecisionConfiguration : IEntityTypeConfiguration<SuggestionDecision>
{
    public const string UniqueSuggestionIndex = "UQ_SuggestionDecision_Suggestion";
    public const int NoteLength = 200;

    public void Configure(EntityTypeBuilder<SuggestionDecision> builder)
    {
        builder.ToTable("SuggestionDecision", table => table.HasCheckConstraint(
            "CK_SuggestionDecision_Quantity",
            "([Decision] IN ('aceptada', 'modificada') AND [FinalQuantity] IS NOT NULL AND [FinalQuantity] > 0) OR ([Decision] = 'rechazada' AND [FinalQuantity] IS NULL)"));
        builder.Property(decision => decision.Decision).HasMaxLength(20).IsUnicode(false);
        builder.Property(decision => decision.FinalQuantity).HasPrecision(18, 3);
        builder.Property(decision => decision.Note).HasMaxLength(NoteLength);
        builder.HasIndex(decision => decision.PurchaseSuggestionId).IsUnique().HasDatabaseName(UniqueSuggestionIndex);
        builder.HasOne<PurchaseSuggestion>().WithOne(suggestion => suggestion.Decision).HasForeignKey<SuggestionDecision>(decision => decision.PurchaseSuggestionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(decision => decision.DecidedByUser).WithMany().HasForeignKey(decision => decision.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
