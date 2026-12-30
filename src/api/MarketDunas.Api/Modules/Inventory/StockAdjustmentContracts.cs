namespace MarketDunas.Api.Modules.Inventory;

public sealed record AdjustmentCreateRequest(Guid? ClientRequestId, string? Reason, string? DocumentReference, string? Notes);

public sealed record AdjustmentUpdateRequest(string? DocumentReference, string? Notes, string? Version);

/// <summary>
/// Cada operación usa su propio campo, para no confundir lo contado, lo perdido y lo correcto. Sin <c>ObservedAt</c> vale el momento actual.
/// </summary>
public sealed record AdjustmentLineRequest(string? CountedQuantity, string? LostQuantity, string? CorrectQuantity, long? CorrectedMovementId, DateTimeOffset? ObservedAt);

public sealed record AdjustmentDecisionRequest(string? Note);

public sealed record AdjustmentSummaryResponse(
    long Id,
    string Reason,
    string Status,
    string? DocumentReference,
    string? Notes,
    int RequestedById,
    string RequestedBy,
    DateTime CreatedAt,
    DateTime? RequestedAt,
    string? DecidedBy,
    DateTime? DecidedAt,
    string? DecisionNote,
    DateTime? ExecutedAt,
    int Lines,
    int Differences);

/// <summary><c>Problem</c> explica por qué la línea no se puede aplicar ahora. Solo se calcula mientras la solicitud está abierta.</summary>
public sealed record AdjustmentLineResponse(
    int ProductId,
    string ProductCode,
    string ProductName,
    string UnitSymbol,
    string? RegisteredQuantity,
    string CorrectedQuantity,
    string Difference,
    string? CurrentQuantity,
    DateTime ObservedAt,
    DateTime RecordedAt,
    AdjustmentCorrectionResponse? Correction,
    AdjustmentMovementResponse? Movement,
    string? Problem);

public sealed record AdjustmentCorrectionResponse(long MovementId, string Type, string? Reason, DateTime OccurredAt, string RecordedQuantity, string CorrectQuantity);

public sealed record AdjustmentMovementResponse(long Id, string Quantity, string BalanceBefore, string BalanceAfter);

public sealed record AdjustmentDetailResponse(AdjustmentSummaryResponse Request, string Version, IReadOnlyList<AdjustmentLineResponse> Lines);

public sealed record StockDifferenceResponse(
    long AdjustmentId,
    string Reason,
    string Status,
    int ProductId,
    string ProductCode,
    string ProductName,
    string UnitSymbol,
    string RegisteredQuantity,
    string CorrectedQuantity,
    string Difference,
    DateTime ObservedAt,
    string RequestedBy,
    string? DecidedBy);

public sealed record StockReconciliationResponse(int Products, IReadOnlyList<StockMismatchResponse> Mismatches);

public sealed record StockMismatchResponse(int ProductId, string ProductCode, string ProductName, string? Balance, string? MovementsTotal, string? LastBalance);
