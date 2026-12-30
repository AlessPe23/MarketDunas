using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Catalog;

namespace MarketDunas.Api.Modules.Inventory;

/// <summary>Existencia vigente. Solo cambia junto con un <see cref="StockMovement"/>, en la misma transacción.</summary>
public sealed class StockBalance
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Product? Product { get; set; }
}

/// <summary>
/// Historial de existencias: no se edita ni se borra. Hoy el único origen es la recepción. Las ventas (D8) y los ajustes
/// (D11) agregarán su columna de origen y ampliarán <c>CK_StockMovement_Source</c>, como define el diseño V2.1.
/// </summary>
public sealed class StockMovement
{
    public const string Receipt = "recepcion";

    public long Id { get; set; }
    public int ProductId { get; set; }
    public required string Type { get; set; }
    public decimal Quantity { get; set; }
    public decimal BalanceAfter { get; set; }
    public long? GoodsReceiptLineId { get; set; }
    public int UserId { get; set; }
    public DateTime OccurredAt { get; set; }
    public Product? Product { get; set; }
    public GoodsReceiptLine? GoodsReceiptLine { get; set; }
    public User? User { get; set; }
}

/// <summary>Mercadería que ya llegó. No registra lo pedido ni lo compara.</summary>
public sealed class GoodsReceipt
{
    public long Id { get; set; }
    public int? SupplierId { get; set; }
    public string? DocumentReference { get; set; }
    public int UserId { get; set; }
    public DateTime ReceivedAt { get; set; }

    /// <summary>Identificador generado por el cliente: repetir el envío no duplica la entrada.</summary>
    public Guid ClientRequestId { get; set; }

    public Supplier? Supplier { get; set; }
    public User? User { get; set; }
    public ICollection<GoodsReceiptLine> Lines { get; } = [];
}

public sealed class GoodsReceiptLine
{
    public long Id { get; set; }
    public long GoodsReceiptId { get; set; }
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public GoodsReceipt? GoodsReceipt { get; set; }
    public Product? Product { get; set; }
}
