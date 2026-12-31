using System.Net;
using System.Net.Http.Json;
using MarketDunas.Api.Infrastructure.Security;
using MarketDunas.Api.Modules.Access;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Tests;

public sealed class AccessApiTests(TestApi api)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task La_primera_cuenta_se_crea_una_sola_vez_aunque_lleguen_dos_solicitudes()
    {
        Assert.True(api.Setup.NeedsSetup);
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], api.Setup.Attempts.Order());
        await ApiAssert.ProblemAsync(
            api.CreateAppClient().PostAsJsonAsync("/api/v1/auth/setup", new { userName = "otra", displayName = "Otra", password = api.Password }, Cancel),
            HttpStatusCode.Conflict, "already_configured");
    }

    [Fact]
    public async Task La_primera_cuenta_reutiliza_los_roles_de_una_base_restaurada_sin_cuentas()
    {
        await using var restored = new TestApi();
        await restored.WithDbAsync(async db =>
        {
            await db.Database.MigrateAsync(Cancel);
            db.Roles.Add(new Role { Name = "Administrador", Permissions = { new RolePermission { Permission = AccessPermissions.ManageAccess } } });
            db.Roles.Add(new Role { Name = "Encargado", Permissions = { new RolePermission { Permission = AccessPermissions.AdjustInventory } } });
            await db.SaveChangesAsync(Cancel);
        });

        var session = await ApiAssert.OkAsync(restored.CreateAppClient().PostAsJsonAsync(
            "/api/v1/auth/setup", new { userName = TestApi.AdminName, displayName = "Primera cuenta", password = restored.Password }, Cancel));

        Assert.Equal(AccessPermissions.All.Count, session["user"]!["permissions"]!.AsArray().Count);
        var roles = await restored.WithDbAsync(db => db.Roles.OrderBy(role => role.Name).Select(role => new { role.Name, Permissions = role.Permissions.Count, Accounts = role.UserRoles.Count }).ToListAsync(Cancel));
        Assert.Equal([new { Name = "Administrador", Permissions = AccessPermissions.All.Count, Accounts = 1 }, new { Name = "Encargado", Permissions = 1, Accounts = 0 }], roles);
    }

    [Fact]
    public async Task Sin_sesion_no_se_consulta_nada()
    {
        var client = api.CreateAppClient();
        foreach (var path in new[] { "inventory/catalog", "products", "stock-movements", "goods-receipts", "purchase-suggestions", "purchase-suggestions/pending", "dashboard", "forecasts/status", "users", "audit-log" })
        {
            await ApiAssert.ProblemAsync(client.GetAsync($"/api/v1/{path}", Cancel), HttpStatusCode.Unauthorized, "not_authenticated");
        }

        var session = await ApiAssert.OkAsync(client.GetAsync("/api/v1/auth/session", Cancel));
        Assert.False((bool)session["needsSetup"]!);
        Assert.Null(session["user"]);
    }

    [Fact]
    public async Task Una_modificacion_sin_la_cabecera_de_la_aplicacion_se_rechaza() =>
        await ApiAssert.ProblemAsync(
            api.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { userName = TestApi.AdminName, password = api.Password }, Cancel),
            HttpStatusCode.Forbidden, "missing_app_header");

    [Fact]
    public async Task La_contrasena_se_guarda_con_hash_y_la_cookie_no_es_legible_por_scripts()
    {
        var response = await api.CreateAppClient().PostAsJsonAsync("/api/v1/auth/login", new { userName = TestApi.AdminName, password = api.Password }, Cancel);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        var hash = await api.WithDbAsync(db => db.Users.Where(user => user.UserName == TestApi.AdminName).Select(user => user.PasswordHash).SingleAsync());
        Assert.DoesNotContain(api.Password, hash, StringComparison.Ordinal);
        Assert.DoesNotContain(hash, await response.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cada_permiso_habilita_solo_su_operacion()
    {
        var (client, _, _, _) = await api.CreateUserAsync(AccessPermissions.ManageCatalog);
        await ApiAssert.OkAsync(client.PostAsJsonAsync("/api/v1/categories", new { name = $"Cat {Guid.NewGuid():N}" }, Cancel));
        await ApiAssert.OkAsync(client.GetAsync("/api/v1/dashboard", Cancel));
        foreach (var path in new[] { "goods-receipts", "purchase-suggestions/requests", "purchase-suggestions/1/decision", "catalog-imports", "catalog-imports/preview", "users", "roles" })
        {
            await ApiAssert.ProblemAsync(client.PostAsJsonAsync($"/api/v1/{path}", new { }, Cancel), HttpStatusCode.Forbidden, "not_allowed");
        }
    }

    [Fact]
    public async Task Quitar_un_permiso_se_aplica_en_la_sesion_abierta_y_desactivar_la_cuenta_la_cierra()
    {
        var (client, name, userId, roleId) = await api.CreateUserAsync(AccessPermissions.ManageCatalog);
        var admin = api.CreateAdminClient();
        await ApiAssert.OkAsync(admin.PutAsJsonAsync($"/api/v1/roles/{roleId}", new { name, permissions = Array.Empty<string>() }, Cancel));
        await ApiAssert.ProblemAsync(client.PostAsJsonAsync("/api/v1/categories", new { name = "X" }, Cancel), HttpStatusCode.Forbidden, "not_allowed");

        await ApiAssert.OkAsync(admin.PutAsJsonAsync($"/api/v1/users/{userId}", new { displayName = "Inactiva", isActive = false, roleIds = new[] { roleId } }, Cancel));
        await ApiAssert.ProblemAsync(client.GetAsync("/api/v1/dashboard", Cancel), HttpStatusCode.Unauthorized, "not_authenticated");
        await ApiAssert.ProblemAsync(
            api.CreateAppClient().PostAsJsonAsync("/api/v1/auth/login", new { userName = name, password = api.Password }, Cancel), HttpStatusCode.Unauthorized, "wrong_credentials");
    }

    [Fact]
    public async Task Cambiar_la_contrasena_cierra_las_otras_sesiones()
    {
        var (client, name, _, _) = await api.CreateUserAsync();
        var other = await api.CreateSignedInClientAsync(name);
        var newPassword = $"nueva-{Guid.NewGuid():N}";
        await ApiAssert.ProblemAsync(client.PostAsJsonAsync("/api/v1/auth/password", new { currentPassword = "equivocada", newPassword }, Cancel), HttpStatusCode.BadRequest, "invalid_user");
        await ApiAssert.OkAsync(client.PostAsJsonAsync("/api/v1/auth/password", new { currentPassword = api.Password, newPassword }, Cancel));
        await ApiAssert.OkAsync(client.GetAsync("/api/v1/dashboard", Cancel));
        await ApiAssert.ProblemAsync(other.GetAsync("/api/v1/dashboard", Cancel), HttpStatusCode.Unauthorized, "not_authenticated");
    }

    [Fact]
    public async Task Cerrar_sesion_invalida_una_copia_de_la_cookie_y_solo_esa_sesion()
    {
        var (_, name, userId, _) = await api.CreateUserAsync();
        var other = await api.CreateSignedInClientAsync(name);
        var login = await api.CreateAppClient().PostAsJsonAsync("/api/v1/auth/login", new { userName = name, password = api.Password }, Cancel);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie")).Split(';')[0];
        await ApiAssert.OkAsync(WithCookie(cookie).GetAsync("/api/v1/dashboard", Cancel));

        Assert.Equal(HttpStatusCode.NoContent, (await WithCookie(cookie).PostAsync("/api/v1/auth/logout", null, Cancel)).StatusCode);
        await ApiAssert.ProblemAsync(WithCookie(cookie).GetAsync("/api/v1/dashboard", Cancel), HttpStatusCode.Unauthorized, "not_authenticated");
        Assert.Null((await ApiAssert.OkAsync(WithCookie(cookie).GetAsync("/api/v1/auth/session", Cancel)))["user"]);
        await ApiAssert.OkAsync(other.GetAsync("/api/v1/dashboard", Cancel));
        // Cerrar una sesión que ya no existe no es un error.
        Assert.Equal(HttpStatusCode.NoContent, (await WithCookie(cookie).PostAsync("/api/v1/auth/logout", null, Cancel)).StatusCode);

        // Volver a activar una cuenta desactivada no revive sus sesiones.
        var admin = api.CreateAdminClient();
        var roleIds = (await ApiAssert.OkAsync(admin.GetAsync("/api/v1/users", Cancel))).AsArray().Single(user => (int)user!["id"]! == userId)!["roleIds"]!.ToJsonString();
        foreach (var isActive in new[] { "false", "true" })
        {
            await ApiAssert.OkAsync(admin.PutAsync($"/api/v1/users/{userId}", new StringContent($"{{\"displayName\":\"Cuenta\",\"isActive\":{isActive},\"roleIds\":{roleIds}}}", System.Text.Encoding.UTF8, "application/json"), Cancel));
        }

        await ApiAssert.ProblemAsync(other.GetAsync("/api/v1/dashboard", Cancel), HttpStatusCode.Unauthorized, "not_authenticated");

        HttpClient WithCookie(string value)
        {
            var client = api.CreateDefaultClient();
            client.DefaultRequestHeaders.Add(RequestOriginGuard.Header, "1");
            client.DefaultRequestHeaders.Add("Cookie", value);
            return client;
        }
    }

    [Fact]
    public async Task Restablecer_la_contrasena_cierra_todas_las_sesiones_y_permite_entrar_con_la_nueva()
    {
        var (client, name, userId, _) = await api.CreateUserAsync();
        var newPassword = $"nueva-{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.NoContent, (await api.CreateAdminClient().PostAsJsonAsync($"/api/v1/users/{userId}/password", new { newPassword }, Cancel)).StatusCode);
        await ApiAssert.ProblemAsync(client.GetAsync("/api/v1/dashboard", Cancel), HttpStatusCode.Unauthorized, "not_authenticated");
        Assert.Equal(0, await api.WithDbAsync(db => db.UserSessions.CountAsync(session => session.UserId == userId && session.EndedAt == null)));
        await ApiAssert.OkAsync(api.CreateAppClient().PostAsJsonAsync("/api/v1/auth/login", new { userName = name, password = newPassword }, Cancel));
    }

    [Fact]
    public async Task Cinco_intentos_fallidos_pausan_la_cuenta()
    {
        var (_, name, _, _) = await api.CreateUserAsync();
        var client = api.CreateAppClient();
        for (var attempt = 0; attempt < LoginThrottle.MaxFailures; attempt++)
        {
            await ApiAssert.ProblemAsync(client.PostAsJsonAsync("/api/v1/auth/login", new { userName = name, password = "incorrecta" }, Cancel), HttpStatusCode.Unauthorized, "wrong_credentials");
        }

        await ApiAssert.ProblemAsync(client.PostAsJsonAsync("/api/v1/auth/login", new { userName = name, password = api.Password }, Cancel), HttpStatusCode.TooManyRequests, "login_paused");
    }

    [Fact]
    public async Task No_se_puede_dejar_al_sistema_sin_quien_administre_los_accesos()
    {
        var admin = api.CreateAdminClient();
        var user = (await ApiAssert.OkAsync(admin.GetAsync("/api/v1/users", Cancel))).AsArray().Single(item => (string?)item!["userName"] == TestApi.AdminName)!;
        var body = new { displayName = "Administración", isActive = false, roleIds = user["roleIds"] };
        await ApiAssert.ProblemAsync(admin.PutAsJsonAsync($"/api/v1/users/{user["id"]}", body, Cancel), HttpStatusCode.Conflict, "last_administrator");
        await ApiAssert.OkAsync(admin.GetAsync("/api/v1/users", Cancel));
    }

    [Fact]
    public async Task Valida_los_datos_de_una_cuenta_nueva()
    {
        var problem = await ApiAssert.ProblemAsync(
            api.CreateAdminClient().PostAsJsonAsync("/api/v1/users", new { userName = "con espacio", displayName = "", password = "corta", roleIds = new[] { -1 } }, Cancel),
            HttpStatusCode.BadRequest, "invalid_user");
        Assert.Equal(["displayName", "password", "roleIds", "userName"], problem["errors"]!.AsObject().Select(error => error.Key).Order());
    }
}
