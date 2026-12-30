using System.Security.Claims;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;

namespace MarketDunas.Api.Modules.Inventory;

public static class InventoryEndpoints
{
    public static IServiceCollection AddInventoryModule(this IServiceCollection services) => services.AddScoped<InventoryService>().AddScoped<StockAdjustmentService>();

    public static void MapInventoryEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/stock-movements", (MarketDunasDbContext db, InventoryService service, CancellationToken cancellationToken, int? productId = null, string? kind = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
            // «kind» es «recepcion» o el motivo de la solicitud que originó el movimiento.
            db.StockMovements.Where(movement => (productId == null || movement.ProductId == productId)
                && (kind == null || movement.Type == kind || movement.StockAdjustmentLine!.StockAdjustment!.Reason == kind)).OrderByDescending(movement => movement.Id)
                .PageAsync(page, pageSize, service.MovementsAsync, cancellationToken));
        routes.MapGet("/goods-receipts", (MarketDunasDbContext db, InventoryService service, CancellationToken cancellationToken, int page = 1, int pageSize = Paging.DefaultPageSize) =>
            db.GoodsReceipts.OrderByDescending(receipt => receipt.Id).PageAsync(page, pageSize, service.ReceiptsAsync, cancellationToken));
        routes.MapPost("/goods-receipts", async (GoodsReceiptRequest request, InventoryService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.ReceiveAsync(request, user.UserId(), cancellationToken)).ToOk()).RequireAuthorization(AccessPermissions.ReceiveGoods);
        routes.MapStockAdjustmentEndpoints();
    }
}
