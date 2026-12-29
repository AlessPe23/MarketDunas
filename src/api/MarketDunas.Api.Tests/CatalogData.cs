using MarketDunas.Api.Modules.Catalog;

namespace MarketDunas.Api.Tests;

/// <summary>Datos sintéticos únicos, para que las pruebas compartan la base sin interferirse.</summary>
internal static class CatalogData
{
    public static string NewCode() => $"DEMO-{Guid.NewGuid():N}"[..20];

    public static async Task<string> AddUnitAsync(TestApi api)
    {
        var code = $"u-{Guid.NewGuid():N}"[..12];
        await api.WithDbAsync(async db =>
        {
            db.Units.Add(new UnitOfMeasure { Code = code, Name = "Unidad Demo", Symbol = "und" });
            await db.SaveChangesAsync();
        });
        return code;
    }

    public static async Task<(int CategoryId, int SupplierId)> AddCategoryAndSupplierAsync(TestApi api)
    {
        var category = new Category { Name = $"Categoría {Guid.NewGuid():N}" };
        var supplier = new Supplier { Name = "Proveedor Demo", LeadTimeDays = 3 };
        await api.WithDbAsync(async db =>
        {
            db.AddRange(category, supplier);
            await db.SaveChangesAsync();
        });
        return (category.Id, supplier.Id);
    }
}
