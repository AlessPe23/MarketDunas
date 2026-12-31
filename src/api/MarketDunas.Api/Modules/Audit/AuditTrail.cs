using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace MarketDunas.Api.Modules.Audit;

/// <summary>
/// Obtiene del propio guardado qué cambió en productos, cuentas y roles, así ninguna operación puede olvidar registrarlo.
/// Se captura antes de guardar y se completa después, cuando ya existen los identificadores nuevos.
/// </summary>
internal sealed class AuditTrail
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    private const string Category = "category";
    private const string Supplier = "supplier";
    private const string Roles = "roles";

    private static readonly (string Property, string Field)[] ProductFields =
    [
        (nameof(Product.Code), "code"), (nameof(Product.Name), "name"), (nameof(Product.Brand), "brand"), (nameof(Product.Presentation), "presentation"),
        (nameof(Product.CategoryId), Category), (nameof(Product.UnitCode), "unit"), (nameof(Product.SupplierId), Supplier),
        (nameof(Product.PurchasePrice), "purchasePrice"), (nameof(Product.SalePrice), "salePrice"), (nameof(Product.IsActive), "isActive"),
    ];

    private static readonly (string Property, string Field)[] UserFields =
        [(nameof(User.UserName), "userName"), (nameof(User.DisplayName), "displayName"), (nameof(User.IsActive), "isActive")];

    private static readonly (string Property, string Field)[] RoleFields = [(nameof(Role.Name), "name")];

    private readonly List<Draft> _drafts = [];

    /// <summary>El valor nuevo se lee después de guardar: una categoría recién creada todavía no tiene identificador.</summary>
    private sealed record Change(string Field, object? From, Func<object?> To);

    private sealed record Draft(string Type, bool IsNew, Func<int> Id, Func<string> Label, List<Change> Changes);

    public bool IsEmpty => _drafts.Count == 0;

    public static AuditTrail Capture(ChangeTracker tracker)
    {
        var trail = new AuditTrail();
        var barcodes = tracker.Entries<ProductBarcode>().ToLookup(entry => Key(entry, nameof(ProductBarcode.ProductId)));
        var userRoles = tracker.Entries<UserRole>().ToLookup(entry => Key(entry, nameof(UserRole.UserId)));
        var permissions = tracker.Entries<RolePermission>().ToLookup(entry => Key(entry, nameof(RolePermission.RoleId)));

        trail.Add<Product>(tracker, AuditEntry.Product, ProductFields, product => product.Id, product => $"{product.Code} · {product.Name}",
            (entry, changes) => AddList(changes, "barcodes", barcodes[(int)entry.Property(nameof(Product.Id)).CurrentValue!], barcode => barcode.Code));
        trail.Add<User>(tracker, AuditEntry.User, UserFields, user => user.Id, user => $"{user.DisplayName} ({user.UserName})", (entry, changes) =>
        {
            if (entry.State == EntityState.Modified && !Equals(entry.OriginalValues[nameof(User.PasswordHash)], entry.CurrentValues[nameof(User.PasswordHash)]))
            {
                changes.Add(new Change("password", null, () => null));
            }

            AddList(changes, Roles, userRoles[(int)entry.Property(nameof(User.Id)).CurrentValue!], userRole => userRole.RoleId);
        });
        trail.Add<Role>(tracker, AuditEntry.Role, RoleFields, role => role.Id, role => role.Name,
            (entry, changes) => AddList(changes, "permissions", permissions[(int)entry.Property(nameof(Role.Id)).CurrentValue!], PermissionName));
        return trail;
    }

    public async Task<List<AuditEntry>> CompleteAsync(MarketDunasDbContext db, Func<string, string, int?, string, IEnumerable<AuditChange>, AuditEntry> create, CancellationToken cancellationToken)
    {
        var categoryIds = Ids(Category);
        var supplierIds = Ids(Supplier);
        var roleIds = Ids(Roles);
        var categories = categoryIds.Count == 0 ? [] : await db.Categories.Where(category => categoryIds.Contains(category.Id)).ToDictionaryAsync(category => category.Id, category => category.Name, cancellationToken);
        var suppliers = supplierIds.Count == 0 ? [] : await db.Suppliers.Where(supplier => supplierIds.Contains(supplier.Id)).ToDictionaryAsync(supplier => supplier.Id, supplier => supplier.Name, cancellationToken);
        var roles = roleIds.Count == 0 ? [] : await db.Roles.Where(role => roleIds.Contains(role.Id)).ToDictionaryAsync(role => role.Id, role => role.Name, cancellationToken);

        return _drafts.ConvertAll(draft => create(
            draft.IsNew ? AuditEntry.Created : AuditEntry.Modified, draft.Type, draft.Id(), draft.Label(),
            draft.Changes.Select(change => new AuditChange(change.Field, Text(change.Field, change.From), Text(change.Field, change.To())))));

        List<int> Ids(string field) =>
            [.. _drafts.SelectMany(draft => draft.Changes).Where(change => change.Field == field).SelectMany(change => new[] { change.From, change.To() })
                .SelectMany(value => value is List<object> list ? list.OfType<int>() : value is int id ? [id] : []).Distinct()];

        string? Text(string field, object? value) => value switch
        {
            null => null,
            List<object> list => list.Count == 0 ? null : string.Join(", ", list.Select(item => Text(field, item)).Order(StringComparer.CurrentCulture)),
            int id => (field switch { Category => categories, Supplier => suppliers, _ => roles }).GetValueOrDefault(id),
            decimal amount => Money.Format(amount),
            bool flag => flag ? "true" : "false",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture),
        };
    }

    private void Add<T>(
        ChangeTracker tracker, string type, (string Property, string Field)[] fields, Func<T, int> id, Func<T, string> label, Action<EntityEntry<T>, List<Change>> addRelated)
        where T : class
    {
        foreach (var entry in tracker.Entries<T>().Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Unchanged).ToList())
        {
            var isNew = entry.State == EntityState.Added;
            var changes = new List<Change>();
            if (entry.State != EntityState.Unchanged)
            {
                foreach (var (name, field) in fields)
                {
                    var property = entry.Property(name);
                    var from = isNew ? null : property.OriginalValue;
                    if (!Equals(from, property.CurrentValue))
                    {
                        changes.Add(new Change(field, from, () => property.CurrentValue));
                    }
                }
            }

            addRelated(entry, changes);
            if (isNew || changes.Count > 0)
            {
                _drafts.Add(new Draft(type, isNew, () => id(entry.Entity), () => label(entry.Entity), changes));
            }
        }
    }

    /// <summary>Anota la lista completa antes y después. Quien la edita la carga entera, así que lo rastreado es todo lo que hay.</summary>
    private static void AddList<T>(List<Change> changes, string field, IEnumerable<EntityEntry<T>> entries, Func<T, object> read)
        where T : class
    {
        var all = entries.ToList();
        if (all.Exists(entry => entry.State is EntityState.Added or EntityState.Deleted))
        {
            var before = all.Where(entry => entry.State != EntityState.Added).Select(entry => read(entry.Entity)).ToList();
            var after = all.Where(entry => entry.State != EntityState.Deleted).Select(entry => entry.Entity).ToList();
            changes.Add(new Change(field, before, () => after.ConvertAll(entity => read(entity))));
        }
    }

    /// <summary>Al quitar un elemento de su lista, EF Core puede vaciar la clave vigente: la original sigue indicando a quién pertenecía.</summary>
    private static int Key(EntityEntry entry, string property) =>
        (int)(entry.State == EntityState.Added ? entry.Property(property).CurrentValue : entry.Property(property).OriginalValue)!;

    private static object PermissionName(RolePermission granted) =>
        AccessPermissions.All.FirstOrDefault(permission => permission.Code == granted.Permission)?.Name ?? granted.Permission;
}
