using System.Text.Json;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Audit;
using MarketDunas.Api.Modules.Catalog;
using MarketDunas.Api.Modules.Forecasting;
using MarketDunas.Api.Modules.Inventory;
using MarketDunas.Api.Modules.Suggestions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MarketDunas.Api.Infrastructure.Persistence;

/// <summary><paramref name="http"/> identifica a quien hace el cambio para el historial; fuera de una solicitud es nulo.</summary>
public sealed class MarketDunasDbContext(DbContextOptions<MarketDunasDbContext> options, IHttpContextAccessor? http = null, TimeProvider? clock = null) : DbContext(options)
{
    private AuditEntry? _auditParent;

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<UnitOfMeasure> Units => Set<UnitOfMeasure>();

    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();

    public DbSet<StockAdjustment> StockAdjustments => Set<StockAdjustment>();
    public DbSet<StockAdjustmentLine> StockAdjustmentLines => Set<StockAdjustmentLine>();

    public DbSet<ForecastRun> ForecastRuns => Set<ForecastRun>();
    public DbSet<DemandForecast> DemandForecasts => Set<DemandForecast>();

    public DbSet<SuggestionRequest> SuggestionRequests => Set<SuggestionRequest>();
    public DbSet<PurchaseSuggestion> PurchaseSuggestions => Set<PurchaseSuggestion>();
    public DbSet<SuggestionDecision> SuggestionDecisions => Set<SuggestionDecision>();

    /// <summary>Guarda los cambios y su historial juntos: si uno falla, no queda ninguno.</summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var trail = AuditTrail.Capture(ChangeTracker);
        if (trail.IsEmpty)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        await using var transaction = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        AuditEntries.AddRange(await trail.CompleteAsync(this, NewAuditEntry, cancellationToken));
        await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return saved;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Usa SaveChangesAsync, que además registra el historial de cambios.");

    /// <summary>Registra la importación; los productos que se guarden después con este contexto quedan enlazados a ella.</summary>
    public void AuditImport(string fileName, IEnumerable<AuditChange> details)
    {
        var entry = NewAuditEntry(AuditEntry.Imported, AuditEntry.Import, null, fileName, details);
        AuditEntries.Add(entry);
        _auditParent = entry;
    }

    private AuditEntry NewAuditEntry(string action, string type, int? id, string label, IEnumerable<AuditChange> changes) => new()
    {
        OccurredAt = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime,
        UserId = http?.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user.UserId() : null,
        Action = action,
        EntityType = type,
        EntityId = id,
        EntityLabel = label.Length > AuditEntryConfiguration.LabelLength ? label[..AuditEntryConfiguration.LabelLength] : label,
        Changes = JsonSerializer.Serialize(changes, AuditTrail.Json),
        Parent = _auditParent,
    };

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketDunasDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>().HavePrecision(3);

    /// <summary>Las fechas se guardan en UTC; al leerlas se marca su zona para que el JSON la incluya.</summary>
    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
