namespace MarketDunas.Api.Modules.Forecasting;

/// <summary>
/// Puerto entre la aplicación y el motor de predicción. Las sugerencias solo conocen esta interfaz, así que el motor puede
/// ser un proceso por lote que escribe en SQL Server o un servicio HTTP sin cambiar nada más (D3 y D4 pendientes).
/// </summary>
public interface IForecastProvider
{
    /// <summary>Motor vigente y su última ejecución válida, sin pronósticos por producto.</summary>
    Task<ForecastSummary> GetSummaryAsync(CancellationToken cancellationToken);

    /// <summary>Pronósticos disponibles para esos productos. Un producto ausente no tiene pronóstico: nunca se completa con un valor inventado.</summary>
    Task<ForecastResult> GetForecastAsync(ForecastQuery query, CancellationToken cancellationToken);
}

/// <summary>Entrada. El periodo lo fija el modelo mientras D15 no defina el horizonte.</summary>
public sealed record ForecastQuery(IReadOnlyCollection<int> ProductIds);

public enum ForecastStatus
{
    /// <summary>Ningún motor ha entregado resultados.</summary>
    NotIntegrated,

    /// <summary>Hay una ejecución completada que se puede usar.</summary>
    Available,
}

public sealed record ForecastSummary(ForecastStatus Status, ForecastModel? Model, IReadOnlyList<ForecastMetricValue> Metrics);

/// <summary>Trazabilidad: qué modelo generó el pronóstico, cuándo y con qué datos.</summary>
public sealed record ForecastModel(int RunId, string Name, string Version, DateTime GeneratedAt, DateOnly DataFrom, DateOnly DataTo);

/// <summary>Métrica informada por el modelo, con su nombre. Cuál será la principal depende de D15.</summary>
public sealed record ForecastMetricValue(string Name, decimal Value);

public sealed record ForecastResult(ForecastSummary Summary, IReadOnlyDictionary<int, ProductForecast> ByProduct);

/// <summary>Demanda estimada de un producto en su unidad de medida, entre ambas fechas incluidas.</summary>
public sealed record ProductForecast(long Id, int ProductId, DateOnly PeriodStart, DateOnly PeriodEnd, decimal PredictedQuantity);
