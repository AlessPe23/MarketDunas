using System.Net.Http.Json;
using MarketDunas.Api.Modules.Catalog;

namespace MarketDunas.Api.Tests;

/// <summary>Datos sintéticos únicos, para que las pruebas compartan la base sin interferirse.</summary>
internal static class CatalogData
{
    public static string NewCode() => $"DEMO-{Guid.NewGuid():N}"[..20];

    public static async Task<string> AddUnitAsync(TestApi api, bool allowsFractions = false)
    {
        var code = $"u-{Guid.NewGuid():N}"[..12];
        await api.WithDbAsync(async db =>
        {
            db.Units.Add(new UnitOfMeasure { Code = code, Name = "Unidad Demo", Symbol = "und", AllowsFractions = allowsFractions });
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

    public static async Task<int> AddProductAsync(TestApi api, bool allowsFractions = false, bool isActive = true)
    {
        var product = new Product { Code = NewCode(), Name = "Producto Demo", UnitCode = await AddUnitAsync(api, allowsFractions), IsActive = isActive };
        await api.WithDbAsync(async db =>
        {
            db.Products.Add(product);
            await db.SaveChangesAsync();
        });
        return product.Id;
    }

    /// <summary>Carga inicial con el flujo real: una cuenta la solicita y otra la autoriza.</summary>
    public static async Task LoadStockAsync(TestApi api, HttpClient requester, string quantity, params int[] productIds)
    {
        const string Path = "/api/v1/stock-adjustments";
        var draft = await ApiAssert.OkAsync(requester.PostAsJsonAsync(Path, new { clientRequestId = Guid.NewGuid(), reason = "carga_inicial", documentReference = "PLANILLA" }));
        var id = (long)draft["request"]!["id"]!;
        foreach (var productId in productIds)
        {
            await ApiAssert.OkAsync(requester.PutAsJsonAsync($"{Path}/{id}/lines/{productId}", new { countedQuantity = quantity }));
        }

        await ApiAssert.OkAsync(requester.PostAsync($"{Path}/{id}/submit", null));
        await ApiAssert.OkAsync((await api.AuthorizerAsync()).PostAsJsonAsync($"{Path}/{id}/authorize", new { }));
    }
}
