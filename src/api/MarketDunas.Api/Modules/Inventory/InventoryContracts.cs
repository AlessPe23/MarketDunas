namespace MarketDunas.Api.Modules.Inventory;

public sealed record GoodsReceiptRequest(Guid? ClientRequestId, int? SupplierId, string? DocumentReference, IReadOnlyList<GoodsReceiptLineRequest>? Lines);

public sealed record GoodsReceiptLineRequest(int ProductId, string? Quantity);

public sealed record GoodsReceiptResponse(
    long Id,
    DateTime ReceivedAt,
    int? SupplierId,
    string? SupplierName,
    string? DocumentReference,
    string UserName,
    IReadOnlyList<GoodsReceiptLineResponse> Lines);

public sealed record GoodsReceiptLineResponse(int ProductId, string ProductCode, string ProductName, string UnitSymbol, string Quantity, string BalanceAfter);

public sealed record StockMovementResponse(
    long Id,
    string Type,
    int ProductId,
    string ProductCode,
    string ProductName,
    string UnitSymbol,
    string Quantity,
    string BalanceAfter,
    DateTime OccurredAt,
    string UserName,
    long? GoodsReceiptId,
    string? SupplierName,
    string? DocumentReference,
    long? StockAdjustmentId,
    string? Reason,
    string? RequestedBy,
    long? CorrectsMovementId,
    long? CorrectedByMovementId);
