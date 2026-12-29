using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Catalog;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Tests;

/// <summary>Restricciones que garantiza SQL Server aunque la aplicación no las compruebe.</summary>
public sealed class PersistenceTests(TestApi api)
{
    [Fact]
    public async Task Las_migraciones_cubren_el_modelo_y_no_quedan_pendientes()
    {
        Assert.Empty(await api.WithDbAsync(db => db.Database.GetPendingMigrationsAsync()));
        Assert.False(await api.WithDbAsync(db => Task.FromResult(db.Database.HasPendingModelChanges())));
    }

    [Fact]
    public async Task No_hay_cuentas_ni_roles_predeterminados()
    {
        Assert.False(await api.WithDbAsync(db => db.Users.AnyAsync(user => !user.UserName.StartsWith("test-"))));
        Assert.False(await api.WithDbAsync(db => db.Roles.AnyAsync(role => !role.Name.StartsWith("test-"))));
    }

    [Fact]
    public async Task El_nombre_de_usuario_es_unico_y_un_rol_asignado_no_se_borra()
    {
        var name = $"test-{Guid.NewGuid():N}";
        await api.WithDbAsync(async db =>
        {
            var user = NewUser(name);
            user.UserRoles.Add(new UserRole { Role = new Role { Name = name } });
            db.Users.Add(user);
            await db.SaveChangesAsync();
        });

        await AssertSqlErrorAsync(2601, () => api.WithDbAsync(async db =>
        {
            db.Users.Add(NewUser(name.ToUpperInvariant()));
            await db.SaveChangesAsync();
        }));
        await AssertSqlErrorAsync(547, () => api.WithDbAsync(db => db.Roles.Where(role => role.Name == name).ExecuteDeleteAsync()));
    }

    [Fact]
    public async Task La_base_rechaza_precios_negativos_y_unidades_inexistentes()
    {
        var unit = await CatalogData.AddUnitAsync(api);
        await AssertSqlErrorAsync(547, () => SaveProductAsync(new Product { Code = CatalogData.NewCode(), Name = "Demo", UnitCode = unit, SalePrice = -0.01m }));
        await AssertSqlErrorAsync(547, () => SaveProductAsync(new Product { Code = CatalogData.NewCode(), Name = "Demo", UnitCode = "no-existe" }));
    }

    [Fact]
    public async Task Los_datos_de_demostracion_se_pueden_cargar_dos_veces_sin_duplicar()
    {
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "demo-reference-data.sql"), TestContext.Current.CancellationToken);
        for (var run = 0; run < 2; run++)
        {
            await api.WithDbAsync(db => db.Database.ExecuteSqlRawAsync(script));
        }

        Assert.Equal(2, await api.WithDbAsync(db => db.Units.CountAsync(unit => unit.Code == "und" || unit.Code == "kg")));
        Assert.Equal(2, await api.WithDbAsync(db => db.Suppliers.CountAsync(supplier => supplier.Name == "Proveedor Demo Uno" || supplier.Name == "Proveedor Demo Dos")));
    }

    private Task SaveProductAsync(Product product) => api.WithDbAsync(async db =>
    {
        db.Products.Add(product);
        await db.SaveChangesAsync();
    });

    // El hash es un marcador sin contraseña asociada.
    private static User NewUser(string name) => new() { UserName = name, DisplayName = "Usuario sintético", PasswordHash = "sin-hash" };

    private static async Task AssertSqlErrorAsync(int number, Func<Task> action)
    {
        var exception = await Record.ExceptionAsync(action);
        Assert.Equal(number, Assert.IsType<SqlException>(exception as SqlException ?? exception?.InnerException).Number);
    }
}
