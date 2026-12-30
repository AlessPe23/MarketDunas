using System.Data;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Inventory;

public sealed class InventoryService(MarketDunasDbContext db, TimeProvider clock)
{
    private const int MaxLines = 200;

    /// <summary>
    /// Registra una entrada: recepción, líneas, existencias y movimientos se guardan juntos o no se guarda nada.
    /// Un producto sin existencia registrada empieza en cero; la carga inicial depende de D11.
    /// </summary>
    public async Task<Outcome<GoodsReceiptResponse>> ReceiveAsync(GoodsReceiptRequest request, int userId, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var reference = errors.Optional("documentReference", request.DocumentReference, GoodsReceiptConfiguration.DocumentReferenceLength);
        if (request.ClientRequestId is not { } requestId || requestId == Guid.Empty)
        {
            errors["clientRequestId"] = "Es obligatorio.";
            requestId = Guid.Empty;
        }

        var lines = request.Lines ?? [];
        if (lines.Count is 0 or > MaxLines)
        {
            errors["lines"] = $"Agrega entre 1 y {MaxLines} productos.";
        }
        else if (lines.DistinctBy(line => line.ProductId).Count() != lines.Count)
        {
            errors["lines"] = "Cada producto puede figurar una sola vez.";
        }

        if (errors.Count > 0)
        {
            return errors.ToProblem("invalid_receipt", "Hay datos de la entrada que corregir.");
        }

        if (await FindByRequestAsync(requestId, cancellationToken) is { } previous)
        {
            return previous;
        }

        var ids = lines.Select(line => line.ProductId).ToList();
        var products = await db.Products.AsNoTracking().Include(product => product.Unit).Where(product => ids.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        var receipt = new GoodsReceipt
        {
            SupplierId = request.SupplierId,
            DocumentReference = reference,
            UserId = userId,
            ReceivedAt = clock.GetUtcNow().UtcDateTime,
            ClientRequestId = requestId,
        };

        for (var index = 0; index < lines.Count; index++)
        {
            var field = $"lines[{index}]";
            if (!products.TryGetValue(lines[index].ProductId, out var product))
            {
                errors[$"{field}.productId"] = "El producto no existe.";
            }
            else if (!product.IsActive)
            {
                errors[$"{field}.productId"] = "El producto está inactivo. Actívalo antes de registrar su entrada.";
            }
            else if (Quantity.Read(lines[index].Quantity, product.Unit!.AllowsFractions, out var quantity) is { } problem)
            {
                errors[$"{field}.quantity"] = problem;
            }
            else
            {
                receipt.Lines.Add(new GoodsReceiptLine { ProductId = product.Id, Quantity = quantity });
            }
        }

        if (request.SupplierId is { } supplierId && !await db.Suppliers.AnyAsync(supplier => supplier.Id == supplierId, cancellationToken))
        {
            errors["supplierId"] = "El proveedor no existe.";
        }

        if (errors.Count > 0)
        {
            return ApiProblems.Create(StatusCodes.Status422UnprocessableEntity, "receipt_rejected", "La entrada no se puede registrar.", errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.GoodsReceipts.Add(receipt);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(GoodsReceiptConfiguration.UniqueRequestIndex))
        {
            // El mismo envío llegó dos veces a la vez: gana el primero.
            await transaction.RollbackAsync(cancellationToken);
            return (await FindByRequestAsync(requestId, cancellationToken))!;
        }

        // Siempre en el mismo orden de producto, para reducir bloqueos mutuos.
        foreach (var line in receipt.Lines.OrderBy(line => line.ProductId))
        {
            db.StockMovements.Add(new StockMovement
            {
                ProductId = line.ProductId,
                Type = StockMovement.Receipt,
                Quantity = line.Quantity,
                BalanceAfter = await IncreaseAsync(line.ProductId, line.Quantity, receipt.ReceivedAt, cancellationToken),
                GoodsReceiptLineId = line.Id,
                UserId = userId,
                OccurredAt = receipt.ReceivedAt,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await FindByRequestAsync(requestId, cancellationToken))!;
    }

    /// <summary>Suma y devuelve el saldo en una sola instrucción; el bloqueo de rango evita crear dos veces la misma existencia.</summary>
    private async Task<decimal> IncreaseAsync(int productId, decimal quantity, DateTime at, CancellationToken cancellationToken)
    {
        // Escala explícita: sin ella el parámetro decimal se envía con dos decimales y redondea la cantidad.
        SqlParameter Amount() => new("@amount", SqlDbType.Decimal) { Precision = 18, Scale = 3, Value = quantity };
        var updated = await db.Database.SqlQuery<decimal>(
            $"""
            UPDATE [StockBalance] WITH (UPDLOCK, SERIALIZABLE) SET [Quantity] = [Quantity] + {Amount()}, [UpdatedAt] = {at}
            OUTPUT inserted.[Quantity] AS [Value] WHERE [ProductId] = {productId}
            """).ToListAsync(cancellationToken);
        if (updated.Count > 0)
        {
            return updated[0];
        }

        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO [StockBalance] ([ProductId], [Quantity], [UpdatedAt]) VALUES ({productId}, {Amount()}, {at})", cancellationToken);
        return quantity;
    }

    private async Task<GoodsReceiptResponse?> FindByRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        (await ReceiptsAsync(db.GoodsReceipts.Where(receipt => receipt.ClientRequestId == requestId), cancellationToken)).SingleOrDefault();

    public async Task<List<GoodsReceiptResponse>> ReceiptsAsync(IQueryable<GoodsReceipt> query, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking().Select(receipt => new
        {
            receipt.Id,
            receipt.ReceivedAt,
            receipt.SupplierId,
            SupplierName = receipt.Supplier!.Name,
            receipt.DocumentReference,
            UserName = receipt.User!.DisplayName,
            Lines = db.StockMovements.Where(movement => movement.GoodsReceiptLine!.GoodsReceiptId == receipt.Id)
                .OrderBy(movement => movement.Product!.Name)
                .Select(movement => new { movement.ProductId, movement.Product!.Code, movement.Product.Name, movement.Product.Unit!.Symbol, movement.Quantity, movement.BalanceAfter })
                .ToList(),
        }).ToListAsync(cancellationToken);
        return rows.ConvertAll(row => new GoodsReceiptResponse(
            row.Id, row.ReceivedAt, row.SupplierId, row.SupplierName, row.DocumentReference, row.UserName,
            row.Lines.ConvertAll(line => new GoodsReceiptLineResponse(
                line.ProductId, line.Code, line.Name, line.Symbol, Quantity.Format(line.Quantity), Quantity.Format(line.BalanceAfter)))));
    }

    public async Task<List<StockMovementResponse>> MovementsAsync(IQueryable<StockMovement> query, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking().Select(movement => new
        {
            movement.Id,
            movement.Type,
            movement.ProductId,
            movement.Product!.Code,
            movement.Product.Name,
            movement.Product.Unit!.Symbol,
            movement.Quantity,
            movement.BalanceAfter,
            movement.OccurredAt,
            UserName = movement.User!.DisplayName,
            ReceiptId = (long?)movement.GoodsReceiptLine!.GoodsReceiptId,
            SupplierName = movement.GoodsReceiptLine.GoodsReceipt!.Supplier!.Name,
            movement.GoodsReceiptLine.GoodsReceipt.DocumentReference,
        }).ToListAsync(cancellationToken);
        return rows.ConvertAll(row => new StockMovementResponse(
            row.Id, row.Type, row.ProductId, row.Code, row.Name, row.Symbol, Quantity.Format(row.Quantity), Quantity.Format(row.BalanceAfter),
            row.OccurredAt, row.UserName, row.ReceiptId, row.SupplierName, row.DocumentReference));
    }
}
