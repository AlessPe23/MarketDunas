namespace MarketDunas.Api.Modules.Access;

/// <summary>
/// Operaciones que el servidor protege. Consultar solo exige haber iniciado sesión. Qué rol recibe cada permiso lo decide
/// quien administra el sistema: aquí no se fija ningún perfil (D9 pendiente).
/// </summary>
public static class AccessPermissions
{
    public const string ManageCatalog = "catalog.manage";
    public const string ImportCatalog = "catalog.import";
    public const string ReceiveGoods = "inventory.receive";
    public const string ManageSuggestions = "suggestions.manage";
    public const string ManageAccess = "access.manage";

    public static readonly IReadOnlyList<PermissionResponse> All =
    [
        new(ManageCatalog, "Editar el catálogo", "Registrar y editar productos, categorías, proveedores y unidades."),
        new(ImportCatalog, "Importar el catálogo", "Cargar productos desde un archivo de Excel."),
        new(ReceiveGoods, "Registrar entradas", "Registrar la mercadería recibida, que aumenta las existencias."),
        new(ManageSuggestions, "Gestionar sugerencias", "Solicitar sugerencias de compra y decidir sobre ellas."),
        new(ManageAccess, "Administrar accesos", "Crear cuentas y definir roles y permisos."),
    ];

    public static bool Exists(string code) => All.Any(permission => permission.Code == code);
}
