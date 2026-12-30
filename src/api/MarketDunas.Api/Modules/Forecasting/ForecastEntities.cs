using MarketDunas.Api.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarketDunas.Api.Modules.Forecasting;

/// <summary>Ejecución de un modelo. La aplicación no crea ninguna: las tablas están vacías hasta integrar el motor.</summary>
public sealed class ForecastRun
{
    public const string Completed = "completada";
    public const string Failed = "fallida";

    public int Id { get; set; }
    public required string ModelName { get; set; }
    public required string ModelVersion { get; set; }
    public DateOnly DataFrom { get; set; }
    public DateOnly DataTo { get; set; }
    public DateTime GeneratedAt { get; set; }
    public required string Status { get; set; }
    public ICollection<DemandForecast> Forecasts { get; } = [];
    public ICollection<ForecastMetric> Metrics { get; } = [];
}

public sealed class DemandForecast
{
    public long Id { get; set; }
    public int ForecastRunId { get; set; }
    public int ProductId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal PredictedQuantity { get; set; }
    public ForecastRun? ForecastRun { get; set; }
    public Product? Product { get; set; }
}

public sealed class ForecastMetric
{
    public int ForecastRunId { get; set; }
    public required string Name { get; set; }
    public decimal Value { get; set; }
}

public sealed class ForecastRunConfiguration : IEntityTypeConfiguration<ForecastRun>
{
    public void Configure(EntityTypeBuilder<ForecastRun> builder)
    {
        builder.ToTable("ForecastRun", table =>
        {
            table.HasCheckConstraint("CK_ForecastRun_Status", "[Status] IN ('completada', 'fallida')");
            table.HasCheckConstraint("CK_ForecastRun_Data", "[DataTo] >= [DataFrom]");
        });
        builder.Property(run => run.ModelName).HasMaxLength(100);
        builder.Property(run => run.ModelVersion).HasMaxLength(50);
        builder.Property(run => run.Status).HasMaxLength(20).IsUnicode(false);
    }
}

public sealed class DemandForecastConfiguration : IEntityTypeConfiguration<DemandForecast>
{
    public void Configure(EntityTypeBuilder<DemandForecast> builder)
    {
        builder.ToTable("DemandForecast", table =>
        {
            table.HasCheckConstraint("CK_DemandForecast_Period", "[PeriodEnd] >= [PeriodStart]");
            table.HasCheckConstraint("CK_DemandForecast_Quantity", "[PredictedQuantity] >= 0");
        });
        builder.Property(forecast => forecast.PredictedQuantity).HasPrecision(18, 3);
        builder.HasIndex(forecast => new { forecast.ForecastRunId, forecast.ProductId, forecast.PeriodStart }).IsUnique().HasDatabaseName("UQ_DemandForecast_Run_Product_Start");
        // Destino de la clave que impide usar en una sugerencia el pronóstico de otro producto.
        builder.HasAlternateKey(forecast => new { forecast.Id, forecast.ProductId }).HasName("UQ_DemandForecast_Id_Product");
        builder.HasOne(forecast => forecast.ForecastRun).WithMany(run => run.Forecasts).HasForeignKey(forecast => forecast.ForecastRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(forecast => forecast.Product).WithMany().HasForeignKey(forecast => forecast.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ForecastMetricConfiguration : IEntityTypeConfiguration<ForecastMetric>
{
    public void Configure(EntityTypeBuilder<ForecastMetric> builder)
    {
        builder.ToTable("ForecastMetric");
        builder.HasKey(metric => new { metric.ForecastRunId, metric.Name });
        builder.Property(metric => metric.Name).HasMaxLength(30);
        builder.Property(metric => metric.Value).HasPrecision(18, 6);
        builder.HasOne<ForecastRun>().WithMany(run => run.Metrics).HasForeignKey(metric => metric.ForecastRunId).OnDelete(DeleteBehavior.Restrict);
    }
}
