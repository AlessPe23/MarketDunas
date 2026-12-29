using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Infrastructure.Security;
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

    public async ValueTask InitializeAsync() => await WithDbAsync(db => db.Database.MigrateAsync());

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
