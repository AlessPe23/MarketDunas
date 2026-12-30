namespace MarketDunas.Api.Modules.Suggestions;

public sealed record SuggestionCreateRequest(Guid? ClientRequestId, IReadOnlyList<int>? ProductIds);

/// <summary><c>finalQuantity</c> solo se envía con <c>modificada</c>: al aceptar vale la sugerida y al rechazar no hay cantidad.</summary>
public sealed record DecisionRequest(string? Decision, string? FinalQuantity, string? Note);

public sealed record SuggestionCreatedResponse(long RequestId, int Suggestions);

public sealed record SuggestionResponse(
    long Id,
    long RequestId,
    DateTime RequestedAt,
    string RequestedBy,
    int ProductId,
    string? StockAtCalculation,
    int? LeadTimeDays,
    string? SuggestedQuantity,
    string? UnavailableReason,
    SuggestionForecastResponse? Forecast,
    SuggestionDecisionResponse? Decision);

public sealed record SuggestionForecastResponse(string ModelName, string ModelVersion, DateTime GeneratedAt, DateOnly PeriodStart, DateOnly PeriodEnd, string PredictedQuantity);

public sealed record SuggestionDecisionResponse(string Decision, string? FinalQuantity, string? Note, string DecidedBy, DateTime DecidedAt);
