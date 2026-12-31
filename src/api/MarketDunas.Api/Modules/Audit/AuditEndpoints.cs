using System.Text.Json;
using MarketDunas.Api.Infrastructure;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Audit;

/// <summary><c>importFile</c>: archivo que originó el cambio, si vino de una importación.</summary>
public sealed record AuditEntryResponse(
    long Id, DateTime OccurredAt, string? UserName, string Action, string EntityType, int? EntityId, string EntityLabel, IReadOnlyList<AuditChange> Changes, string? ImportFile);

public static class AuditEndpoints
{
    /// <summary>
    /// Historial de cambios, completo y solo para quien administra los accesos (hoy, el rol «Administrador»). Regla provisional
    /// hasta definir los perfiles de D9. Sin <c>entityId</c> una importación figura una sola vez; sus productos se consultan uno por uno.
    /// </summary>
    public static void MapAuditEndpoints(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/audit-log", (
            MarketDunasDbContext db, CancellationToken cancellationToken,
            string? type = null, int? entityId = null, DateOnly? from = null, DateOnly? to = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        {
            var errors = new FieldErrors();
            if (entityId is not null && type is null)
            {
                errors["type"] = "Es obligatorio si se indica «entityId».";
            }

            var (start, end) = PeruTime.Range(from, to, errors);
            return db.AuditEntries
                .Where(entry => (type == null || entry.EntityType == type)
                    && (entityId == null ? entry.ParentId == null : entry.EntityId == entityId)
                    && (start == null || entry.OccurredAt >= start) && (end == null || entry.OccurredAt < end))
                .OrderByDescending(entry => entry.Id)
                .PageAsync(page, pageSize, ReadAsync, cancellationToken, errors);
        }).RequireAuthorization(AccessPermissions.ManageAccess);

    private static async Task<List<AuditEntryResponse>> ReadAsync(IQueryable<AuditEntry> query, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking().Select(entry => new { Entry = entry, UserName = entry.By!.DisplayName, ImportFile = entry.Parent!.EntityLabel }).ToListAsync(cancellationToken);
        return rows.ConvertAll(row => new AuditEntryResponse(
            row.Entry.Id, row.Entry.OccurredAt, row.UserName, row.Entry.Action, row.Entry.EntityType, row.Entry.EntityId, row.Entry.EntityLabel,
            JsonSerializer.Deserialize<List<AuditChange>>(row.Entry.Changes, AuditTrail.Json)!, row.ImportFile));
    }
}
