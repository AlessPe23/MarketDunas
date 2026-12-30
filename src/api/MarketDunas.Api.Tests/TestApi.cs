using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Infrastructure.Security;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Tests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

[assembly: AssemblyFixture(typeof(TestApi))]

namespace MarketDunas.Api.Tests;

/// <summary>
/// API en memoria contra una base temporal de SQL Server. La base se crea con las migraciones y se elimina al terminar.
/// Nunca usa MarketDunas_Dev: el nombre lleva un identificador nuevo en cada ejecución.
/// Otro servidor: variable de entorno MARKETDUNAS_TEST_SERVER.
/// </summary>
public sealed class TestApi : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _connectionString = new SqlConnectionStringBuilder
    {
        DataSource = Environment.GetEnvironmentVariable("MARKETDUNAS_TEST_SERVER") ?? "localhost",
        InitialCatalog = $"MarketDunas_Test_{Guid.NewGuid():N}",
        IntegratedSecurity = true,
        Encrypt = true,
        TrustServerCertificate = true,
    }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // El entorno Testing no carga User Secrets.
        builder.UseEnvironment(LocalDevelopmentOnly.TestingEnvironment);
        builder.UseSetting("ConnectionStrings:MarketDunas", _connectionString);
        // Los rechazos esperados de SQL Server no deben llenar la salida de las pruebas.
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Critical).AddFilter(null, LogLevel.Critical));
    }

    public const string AdminName = "test-admin";

    /// <summary>Contraseña aleatoria de cada ejecución: ninguna prueba depende de una fija.</summary>
    public string Password { get; } = $"clave-{Guid.NewGuid():N}";

    /// <summary>Cuentas y roles que dejan las migraciones, antes de crear la primera cuenta. Debe ser cero.</summary>
    public int AccountsAfterMigration { get; private set; }

    /// <summary>Estado de la sesión y resultado de los dos intentos simultáneos de crear la primera cuenta.</summary>
    public (bool NeedsSetup, HttpStatusCode[] Attempts) Setup { get; private set; }

    public async ValueTask InitializeAsync()
    {
        await WithDbAsync(db => db.Database.MigrateAsync());
        AccountsAfterMigration = await WithDbAsync(async db => await db.Users.CountAsync() + await db.Roles.CountAsync());
        var session = await CreateAppClient().GetFromJsonAsync<JsonNode>("/api/v1/auth/session");
        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => CreateAppClient().PostAsJsonAsync(
            "/api/v1/auth/setup", new { userName = AdminName, displayName = "Administración de prueba", password = Password })));
        Setup = ((bool)session!["needsSetup"]!, [.. attempts.Select(attempt => attempt.StatusCode)]);
    }

    /// <summary>Cliente sin sesión que envía la cabecera de la aplicación.</summary>
    public HttpClient CreateAppClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(RequestOriginGuard.Header, "1");
        return client;
    }

    public HttpClient CreateAdminClient() => CreateSignedInClientAsync(AdminName).GetAwaiter().GetResult();

    public async Task<HttpClient> CreateSignedInClientAsync(string userName)
    {
        var client = CreateAppClient();
        (await client.PostAsJsonAsync("/api/v1/auth/login", new { userName, password = Password })).EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>Crea una cuenta con un rol que solo tiene esos permisos y devuelve su cliente con sesión iniciada.</summary>
    public async Task<(HttpClient Client, string UserName, int UserId, int RoleId)> CreateUserAsync(params string[] permissions)
    {
        var admin = CreateAdminClient();
        var name = $"test-{Guid.NewGuid():N}"[..20];
        var role = await (await admin.PostAsJsonAsync("/api/v1/roles", new { name, permissions })).Content.ReadFromJsonAsync<JsonNode>();
        var roleId = (int)role!["id"]!;
        var user = await (await admin.PostAsJsonAsync("/api/v1/users", new { userName = name, displayName = "Cuenta de prueba", password = Password, roleIds = new[] { roleId } }))
            .Content.ReadFromJsonAsync<JsonNode>();
        return (await CreateSignedInClientAsync(name), name, (int)user!["id"]!, roleId);
    }

    private HttpClient? _authorizer;

    /// <summary>Cuenta distinta de la administración, para autorizar lo que esta solicita.</summary>
    public async Task<HttpClient> AuthorizerAsync() =>
        _authorizer ??= (await CreateUserAsync(AccessPermissions.AuthorizeInventory)).Client;

    public override async ValueTask DisposeAsync()
    {
        await WithDbAsync(db => db.Database.EnsureDeletedAsync());
        await base.DisposeAsync();
    }

    public async Task<T> WithDbAsync<T>(Func<MarketDunasDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<MarketDunasDbContext>());
    }

    public Task WithDbAsync(Func<MarketDunasDbContext, Task> action) =>
        WithDbAsync(async db =>
        {
            await action(db);
            return true;
        });
}
