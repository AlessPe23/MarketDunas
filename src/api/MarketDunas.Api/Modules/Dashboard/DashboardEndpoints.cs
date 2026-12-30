using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Suggestions;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Dashboard;

public sealed record DashboardResponse(
    ProductFigures Products,
    StockFigures Stock,
    ReceiptFigures Receipts,
    SuggestionFigures Suggestions,
    IReadOnlyList<WeekFigures> Weeks,
    IReadOnlyList<CategoryFigures> Categories);

public sealed record ProductFigures(int Active, int Inactive, int WithoutPrice, int WithoutSupplier);

/// <summary>Productos activos según su existencia. <c>unknown</c>: sin existencia registrada, que es distinto de agotado.</summary>
public sealed record StockFigures(int InStock, int Out, int Unknown);

public sealed record ReceiptFigures(int Last30Days, int ProductsLast30Days);

public sealed record SuggestionFigures(int Pending, int Accepted, int Modified, int Rejected);

/// <summary>Entradas de una semana (de lunes a domingo, hora de Perú). No se suman cantidades: los productos usan unidades distintas.</summary>
public sealed record WeekFigures(DateOnly Start, int Receipts, int Products);

public sealed record CategoryFigures(int? Id, string? Name, int Products, int InStock);

/// <summary>Indicadores calculados en SQL Server en cada consulta. Las ventas no figuran porque su módulo depende de D8.</summary>
public static class DashboardEndpoints
{
    private const int Weeks = 12;

    /// <summary>Perú no usa horario de verano.</summary>
    private static readonly TimeSpan PeruOffset = TimeSpan.FromHours(-5);

    public static void MapDashboardEndpoints(this IEndpointRouteBuilder routes) => routes.MapGet("/dashboard", GetAsync);

    private static async Task<DashboardResponse> GetAsync(MarketDunasDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now + PeruOffset);
        var firstWeek = Monday(today).AddDays(-7 * (Weeks - 1));
        var monthAgo = now.AddDays(-30);

        var active = await db.Products.CountAsync(product => product.IsActive, cancellationToken);
        var inStock = await db.StockBalances.CountAsync(balance => balance.Product!.IsActive && balance.Quantity > 0, cancellationToken);
        var outOfStock = await db.StockBalances.CountAsync(balance => balance.Product!.IsActive && balance.Quantity == 0, cancellationToken);

        var receipts = await db.GoodsReceipts.Where(receipt => receipt.ReceivedAt >= firstWeek.ToDateTime(TimeOnly.MinValue) - PeruOffset)
            .Select(receipt => new { receipt.ReceivedAt, Products = receipt.Lines.Select(line => line.ProductId) }).ToListAsync(cancellationToken);
        var byWeek = receipts.ToLookup(receipt => Monday(DateOnly.FromDateTime(receipt.ReceivedAt + PeruOffset)));

        var decisions = await db.SuggestionDecisions.GroupBy(decision => decision.Decision)
            .Select(group => new { group.Key, Count = group.Count() }).ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);

        var categories = await db.Products.Where(product => product.IsActive).GroupBy(product => product.CategoryId)
            .Select(group => new { group.Key, Count = group.Count() }).ToListAsync(cancellationToken);
        var stocked = await db.StockBalances.Where(balance => balance.Product!.IsActive && balance.Quantity > 0).GroupBy(balance => balance.Product!.CategoryId)
            .Select(group => new { group.Key, Count = group.Count() }).ToListAsync(cancellationToken);
        var names = await db.Categories.ToDictionaryAsync(category => category.Id, category => category.Name, cancellationToken);

        return new DashboardResponse(
            new ProductFigures(
                active,
                await db.Products.CountAsync(product => !product.IsActive, cancellationToken),
                await db.Products.CountAsync(product => product.IsActive && product.SalePrice == null, cancellationToken),
                await db.Products.CountAsync(product => product.IsActive && product.SupplierId == null, cancellationToken)),
            new StockFigures(inStock, outOfStock, active - inStock - outOfStock),
            new ReceiptFigures(
                await db.GoodsReceipts.CountAsync(receipt => receipt.ReceivedAt >= monthAgo, cancellationToken),
                await db.GoodsReceiptLines.Where(line => line.GoodsReceipt!.ReceivedAt >= monthAgo).Select(line => line.ProductId).Distinct().CountAsync(cancellationToken)),
            new SuggestionFigures(
                await db.PurchaseSuggestions.CountAsync(suggestion => suggestion.Decision == null, cancellationToken),
                decisions.GetValueOrDefault(SuggestionDecision.Accepted),
                decisions.GetValueOrDefault(SuggestionDecision.Modified),
                decisions.GetValueOrDefault(SuggestionDecision.Rejected)),
            [.. Enumerable.Range(0, Weeks).Select(index => firstWeek.AddDays(7 * index))
                .Select(start => new WeekFigures(start, byWeek[start].Count(), byWeek[start].SelectMany(receipt => receipt.Products).Distinct().Count()))],
            [.. categories.OrderByDescending(group => group.Count).ThenBy(group => group.Key)
                .Select(group => new CategoryFigures(
                    group.Key, group.Key is { } id ? names[id] : null, group.Count, stocked.Find(other => other.Key == group.Key)?.Count ?? 0))]);
    }

    private static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
