using System.Data;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Inventory;

/// <summary>Únicas operaciones que leen con bloqueo o cambian <see cref="StockBalance"/>. Se usan dentro de una transacción, en orden de producto.</summary>
internal static class StockLedger
{
    /// <summary>Bloquea la existencia hasta el final de la transacción y la devuelve; nulo si el producto está «Sin dato».</summary>
    public static async Task<decimal?> LockStockAsync(this MarketDunasDbContext db, int productId, CancellationToken cancellationToken)
    {
        var rows = await db.Database.SqlQuery<decimal>(
            $"SELECT [Quantity] AS [Value] FROM [StockBalance] WITH (UPDLOCK, HOLDLOCK) WHERE [ProductId] = {productId}").ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }

    /// <summary>Suma (o resta) y devuelve el saldo en una sola instrucción. La base rechaza un saldo negativo.</summary>
    public static async Task<decimal> AddStockAsync(this MarketDunasDbContext db, int productId, decimal quantity, DateTime at, CancellationToken cancellationToken)
    {
        // Escala explícita: sin ella el parámetro decimal se envía con dos decimales y redondea la cantidad.
        var amount = new SqlParameter("@amount", SqlDbType.Decimal) { Precision = 18, Scale = 3, Value = quantity };
        var updated = await db.Database.SqlQuery<decimal>(
            $"""
            UPDATE [StockBalance] SET [Quantity] = [Quantity] + {amount}, [UpdatedAt] = {at}
            OUTPUT inserted.[Quantity] AS [Value] WHERE [ProductId] = {productId}
            """).ToListAsync(cancellationToken);
        return updated.Count == 1 ? updated[0] : throw new InvalidOperationException($"El producto {productId} no tiene existencia registrada.");
    }
}
