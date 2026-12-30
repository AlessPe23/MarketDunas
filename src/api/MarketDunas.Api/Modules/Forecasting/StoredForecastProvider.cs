using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Forecasting;

/// <summary>Lee la última ejecución completada en SQL Server. Sin ejecuciones responde «no integrado» y ningún pronóstico.</summary>
public sealed class StoredForecastProvider(MarketDunasDbContext db) : IForecastProvider
{
    public async Task<ForecastSummary> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var run = await db.ForecastRuns.AsNoTracking().Include(candidate => candidate.Metrics).Where(candidate => candidate.Status == ForecastRun.Completed)
            .OrderByDescending(candidate => candidate.GeneratedAt).ThenByDescending(candidate => candidate.Id).FirstOrDefaultAsync(cancellationToken);
        return run is null
            ? new ForecastSummary(ForecastStatus.NotIntegrated, null, [])
            : new ForecastSummary(
                ForecastStatus.Available,
                new ForecastModel(run.Id, run.ModelName, run.ModelVersion, run.GeneratedAt, run.DataFrom, run.DataTo),
                [.. run.Metrics.OrderBy(metric => metric.Name).Select(metric => new ForecastMetricValue(metric.Name, metric.Value))]);
    }

    public async Task<ForecastResult> GetForecastAsync(ForecastQuery query, CancellationToken cancellationToken)
    {
        var summary = await GetSummaryAsync(cancellationToken);
        if (summary.Model is not { } model)
        {
            return new ForecastResult(summary, new Dictionary<int, ProductForecast>());
        }

        var forecasts = await db.DemandForecasts.AsNoTracking()
            .Where(forecast => forecast.ForecastRunId == model.RunId && query.ProductIds.Contains(forecast.ProductId))
            .OrderBy(forecast => forecast.PeriodStart)
            .Select(forecast => new ProductForecast(forecast.Id, forecast.ProductId, forecast.PeriodStart, forecast.PeriodEnd, forecast.PredictedQuantity))
            .ToListAsync(cancellationToken);
        return new ForecastResult(summary, forecasts.DistinctBy(forecast => forecast.ProductId).ToDictionary(forecast => forecast.ProductId));
    }
}
