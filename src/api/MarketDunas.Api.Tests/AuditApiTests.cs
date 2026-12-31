using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using MarketDunas.Api.Modules.Access;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Tests;

public sealed class AuditApiTests(TestApi api)
{
    private const string Log = "/api/v1/audit-log";
    private readonly HttpClient _client = api.CreateAdminClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Un_cambio_de_producto_registra_quien_que_campos_y_ambos_valores()
    {
        var (editor, _, _, _) = await api.CreateUserAsync(AccessPermissions.ManageCatalog);
        var (categoryId, supplierId) = await CatalogData.AddCategoryAndSupplierAsync(api);
        var category = await api.WithDbAsync(db => db.Categories.Where(item => item.Id == categoryId).Select(item => item.Name).SingleAsync());
        var (code, unitCode, barcode) = (CatalogData.NewCode(), await CatalogData.AddUnitAsync(api), $"{Random.Shared.NextInt64(1_000_000_000_000, 9_999_999_999_999)}33");
        var product = await ApiAssert.OkAsync(_client.PostAsJsonAsync("/api/v1/products", new { code, name = "Té", unitCode, salePrice = "2.50" }, Cancel));
        var edit = new { code, name = "Té", unitCode, salePrice = "3.00", categoryId, supplierId, barcodes = new[] { barcode }, version = (string)product["version"]! };
        var edited = await ApiAssert.OkAsync(editor.PutAsJsonAsync($"/api/v1/products/{product["id"]}", edit, Cancel));
        await ApiAssert.OkAsync(editor.PostAsJsonAsync($"/api/v1/products/{product["id"]}/deactivate", new { version = (string)edited["version"]! }, Cancel));

        var entries = await EntriesAsync("producto", (int)product["id"]!);
        Assert.Equal(["modificado", "modificado", "creado"], entries.Select(entry => (string)entry!["action"]!));
        Assert.Equal(["Cuenta de prueba", "Cuenta de prueba", "Administración de prueba"], entries.Select(entry => (string)entry!["userName"]!));
        Assert.Equal(["isActive: true > false"], Changes(entries[0]!));
        Assert.Equal([$"category:  > {category}", "supplier:  > Proveedor Demo", "salePrice: 2.50 > 3.00", $"barcodes:  > {barcode}"], Changes(entries[1]!));
        Assert.Equal($"{code} · Té", (string?)entries[1]!["entityLabel"]);
        Assert.EndsWith("Z", (string?)entries[1]!["occurredAt"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Guardar_sin_cambios_o_un_guardado_rechazado_no_dejan_registro()
    {
        var (code, unitCode) = (CatalogData.NewCode(), await CatalogData.AddUnitAsync(api));
        var product = await ApiAssert.OkAsync(_client.PostAsJsonAsync("/api/v1/products", new { code, name = "Demo", unitCode }, Cancel));
        var other = await ApiAssert.OkAsync(_client.PostAsJsonAsync("/api/v1/products", new { code = CatalogData.NewCode(), name = "Otro", unitCode }, Cancel));
        var same = await ApiAssert.OkAsync(_client.PutAsJsonAsync($"/api/v1/products/{product["id"]}", new { code, name = "Demo", unitCode, version = (string)product["version"]! }, Cancel));
        await ApiAssert.ProblemAsync(
            _client.PutAsJsonAsync($"/api/v1/products/{product["id"]}", new { code = (string)other["code"]!, name = "X", unitCode, version = (string)same["version"]! }, Cancel), HttpStatusCode.Conflict, "product_code_exists");
        Assert.Single(await EntriesAsync("producto", (int)product["id"]!));
    }

    [Fact]
    public async Task Registra_cambios_de_cuentas_roles_y_permisos_sin_guardar_contrasenas()
    {
        var (client, name, userId, roleId) = await api.CreateUserAsync(AccessPermissions.ManageCatalog);
        var second = await ApiAssert.OkAsync(_client.PostAsJsonAsync("/api/v1/roles", new { name = $"{name}-2", permissions = Array.Empty<string>() }, Cancel));
        await ApiAssert.OkAsync(_client.PutAsJsonAsync($"/api/v1/roles/{roleId}", new { name, permissions = new[] { AccessPermissions.ReceiveGoods } }, Cancel));
        await ApiAssert.OkAsync(_client.PutAsJsonAsync($"/api/v1/users/{userId}", new { displayName = "Nuevo nombre", isActive = true, roleIds = new[] { (int)second["id"]! } }, Cancel));
        var newPassword = $"nueva-{Guid.NewGuid():N}";
        await ApiAssert.OkAsync(client.PostAsJsonAsync("/api/v1/auth/password", new { currentPassword = api.Password, newPassword }, Cancel));

        var user = await EntriesAsync("usuario", userId);
        Assert.Equal(["password:  > "], Changes(user[0]!));
        Assert.Equal("Nuevo nombre", (string?)user[0]!["userName"]);
        Assert.Equal(["displayName: Cuenta de prueba > Nuevo nombre", $"roles: {name} > {name}-2"], Changes(user[1]!));
        Assert.Equal([$"userName:  > {name}", "displayName:  > Cuenta de prueba", "isActive:  > true", $"roles:  > {name}"], Changes(user[2]!));
        var role = await EntriesAsync("rol", roleId);
        Assert.Equal(["permissions: Editar el catálogo > Registrar entradas"], Changes(role[0]!));

        var hash = await api.WithDbAsync(db => db.Users.Where(account => account.Id == userId).Select(account => account.PasswordHash).SingleAsync());
        foreach (var secret in new[] { newPassword, api.Password, hash })
        {
            Assert.False(await api.WithDbAsync(db => db.AuditEntries.AnyAsync(entry => entry.Changes.Contains(secret))));
        }
    }

    [Fact]
    public async Task Actualizar_el_hash_al_entrar_no_figura_como_cambio_de_contrasena()
    {
        var (_, name, userId, _) = await api.CreateUserAsync();
        // Formato anterior de Identity: sigue siendo válido, pero obliga a renovar el hash al entrar.
        var old = new PasswordHasher<User>(Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions { CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2 })).HashPassword(null!, api.Password);
        await api.WithDbAsync(db => db.Users.Where(user => user.Id == userId).ExecuteUpdateAsync(update => update.SetProperty(user => user.PasswordHash, old), Cancel));
        var client = await api.CreateSignedInClientAsync(name);
        await ApiAssert.OkAsync(client.GetAsync("/api/v1/dashboard", Cancel));
        Assert.NotEqual(old, await api.WithDbAsync(db => db.Users.Where(user => user.Id == userId).Select(user => user.PasswordHash).SingleAsync()));
        Assert.Single(await EntriesAsync("usuario", userId));
    }

    [Fact]
    public async Task Solo_quien_administra_los_accesos_ve_el_historial_y_lo_ve_completo()
    {
        await CatalogData.AddProductAsync(api);
        // Todos los permisos menos el de administrar accesos.
        var (manager, _, _, _) = await api.CreateUserAsync([.. AccessPermissions.All.Select(permission => permission.Code).Where(code => code != AccessPermissions.ManageAccess)]);
        foreach (var type in new[] { "producto", "importacion", "usuario", "rol" })
        {
            await ApiAssert.OkAsync(_client.GetAsync($"{Log}?type={type}", Cancel));
            await ApiAssert.ProblemAsync(manager.GetAsync($"{Log}?type={type}", Cancel), HttpStatusCode.Forbidden, "not_allowed");
        }

        await ApiAssert.ProblemAsync(manager.GetAsync(Log, Cancel), HttpStatusCode.Forbidden, "not_allowed");
        await ApiAssert.ProblemAsync(_client.GetAsync($"{Log}?entityId=1", Cancel), HttpStatusCode.BadRequest, "invalid_query");
    }

    [Theory]
    [InlineData("UPDATE [AuditEntry] SET [Action] = 'creado'")]
    [InlineData("DELETE FROM [AuditEntry]")]
    public async Task La_base_impide_modificar_o_borrar_el_historial(string sql)
    {
        await CatalogData.AddProductAsync(api);
        var exception = await Assert.ThrowsAsync<SqlException>(() => api.WithDbAsync(db => db.Database.ExecuteSqlRawAsync(sql, Cancel)));
        Assert.Equal(51011, exception.Number);
    }

    private async Task<JsonArray> EntriesAsync(string type, int id) =>
        (await ApiAssert.OkAsync(_client.GetAsync($"{Log}?type={type}&entityId={id}", Cancel)))["items"]!.AsArray();

    private static IEnumerable<string> Changes(JsonNode entry) => entry["changes"]!.AsArray().Select(change => $"{change!["field"]}: {change["from"]} > {change["to"]}");
}
