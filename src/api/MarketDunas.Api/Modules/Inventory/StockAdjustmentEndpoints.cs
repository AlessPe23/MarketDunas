using System.Security.Claims;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;

namespace MarketDunas.Api.Modules.Inventory;

/// <summary>Rutas de D11. Quien solicita y quien autoriza salen siempre de la sesión, nunca del cuerpo de la petición.</summary>
public static class StockAdjustmentEndpoints
{
    public static void MapStockAdjustmentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/stock-adjustments");
        group.MapGet("/", (StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken,
            string? status = null, string? reason = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        {
            var errors = new FieldErrors();
            if (status is not null && !StockAdjustment.Statuses.Contains(status))
            {
                errors["status"] = "El estado no existe.";
            }

            CheckReason(reason, StockAdjustment.Reasons, errors);
            return errors.Count > 0
                ? Task.FromResult<IResult>(errors.ToQueryProblem())
                : service.Visible(user.UserId()).Where(adjustment => (status == null || adjustment.Status == status) && (reason == null || adjustment.Reason == reason))
                    .OrderByDescending(adjustment => adjustment.Id).PageAsync(page, pageSize, service.SummariesAsync, cancellationToken);
        });
        group.MapGet("/{id:long}", async (long id, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.DetailAsync(id, user.UserId(), cancellationToken)).ToOk());

        var request = group.MapGroup("").RequireAuthorization(AccessPermissions.AdjustInventory);
        request.MapPost("/", async (AdjustmentCreateRequest body, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.CreateAsync(body, user.UserId(), cancellationToken)).ToOk());
        request.MapPut("/{id:long}", async (long id, AdjustmentUpdateRequest body, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.UpdateAsync(id, body, user.UserId(), cancellationToken)).ToOk());
        request.MapPut("/{id:long}/lines/{productId:int}", async (long id, int productId, AdjustmentLineRequest body, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.SaveLineAsync(id, productId, body, user.UserId(), cancellationToken)).ToOk());
        request.MapDelete("/{id:long}/lines/{productId:int}", async (long id, int productId, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.RemoveLineAsync(id, productId, user.UserId(), cancellationToken)).ToOk());
        request.MapPost("/{id:long}/submit", async (long id, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.SubmitAsync(id, user.UserId(), cancellationToken)).ToOk());
        request.MapPost("/{id:long}/discard", async (long id, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.DiscardAsync(id, user.UserId(), cancellationToken)).ToOk());

        var decide = group.MapGroup("").RequireAuthorization(AccessPermissions.AuthorizeInventory);
        decide.MapPost("/{id:long}/authorize", async (long id, AdjustmentDecisionRequest body, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.AuthorizeAsync(id, body, user.UserId(), cancellationToken)).ToOk());
        decide.MapPost("/{id:long}/reject", async (long id, AdjustmentDecisionRequest body, StockAdjustmentService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.RejectAsync(id, body, user.UserId(), cancellationToken)).ToOk());

        // Cada motivo se consulta por separado: una diferencia de conteo no es una merma.
        routes.MapGet("/stock-differences", (MarketDunasDbContext db, StockAdjustmentService service, CancellationToken cancellationToken,
            string reason = StockAdjustment.CountDifference, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        {
            var errors = new FieldErrors();
            CheckReason(reason, [StockAdjustment.CountDifference, StockAdjustment.Shrinkage, StockAdjustment.Damage, StockAdjustment.EntryError], errors);
            return errors.Count > 0
                ? Task.FromResult<IResult>(errors.ToQueryProblem())
                : db.StockAdjustmentLines.Where(line => line.StockAdjustment!.Reason == reason && line.Difference != 0
                        && (line.StockAdjustment.Status == StockAdjustment.Pending || line.StockAdjustment.Status == StockAdjustment.Executed))
                    .OrderByDescending(line => line.Id).PageAsync(page, pageSize, service.DifferencesAsync, cancellationToken);
        });
        routes.MapGet("/stock-reconciliation", (StockAdjustmentService service, CancellationToken cancellationToken) => service.ReconcileAsync(cancellationToken))
            .RequireAuthorization(AccessPermissions.AuthorizeInventory);
    }

    private static void CheckReason(string? reason, string[] allowed, FieldErrors errors)
    {
        if (reason is not null && !allowed.Contains(reason))
        {
            errors["reason"] = "El motivo no existe.";
        }
    }
}
