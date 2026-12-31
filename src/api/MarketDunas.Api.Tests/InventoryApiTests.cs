using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using MarketDunas.Api.Infrastructure;
using MarketDunas.Api.Modules.Inventory;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Tests;

public sealed class InventoryApiTests(TestApi api)
{
    private const string Receipts = "/api/v1/goods-receipts";
    private readonly HttpClient _client = api.CreateAdminClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Una_entrada_aumenta_la_existencia_y_deja_un_movimiento_con_su_origen()
    {
        var id = await AddCountedProductAsync(allowsFractions: true);
        await ApiAssert.OkAsync(ReceiveAsync(Guid.NewGuid(), (id, "10")));
        var receipt = await ApiAssert.OkAsync(ReceiveAsync(Guid.NewGuid(), (id, "2.125")));

        Assert.Equal("12.125", (string?)receipt["lines"]![0]!["balanceAfter"]);
        Assert.Equal("12.125", await StockAsync(id));
        var movements = await ApiAssert.OkAsync(_client.GetAsync($"/api/v1/stock-movements?productId={id}", Cancel));
        Assert.Equal(["2.125", "10", "0"], movements["items"]!.AsArray().Select(movement => (string)movement!["quantity"]!));
        Assert.Equal((long)receipt["id"]!, (long)movements["items"]![0]!["goodsReceiptId"]!);
        Assert.EndsWith("Z", (string?)movements["items"]![0]!["occurredAt"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_entrada_no_convierte_un_producto_sin_dato_en_existencia()
    {
        var loaded = await AddCountedProductAsync();
        var unknown = await AddProductAsync();
        var problem = await ApiAssert.ProblemAsync(ReceiveAsync(Guid.NewGuid(), (loaded, "5"), (unknown, "5")), HttpStatusCode.UnprocessableEntity, "receipt_rejected");
        Assert.Contains("Sin dato", (string?)problem["errors"]!["lines[1].productId"], StringComparison.Ordinal);
        Assert.Null(await StockAsync(unknown));
        Assert.Equal("0", await StockAsync(loaded));
        Assert.False(await api.WithDbAsync(db => db.StockMovements.AnyAsync(movement => movement.ProductId == unknown)));
        await ApiAssert.OkAsync(ReceiveAsync(Guid.NewGuid(), (loaded, "5")));
        Assert.Equal("5", await StockAsync(loaded));
    }

    [Fact]
    public async Task Repetir_el_mismo_envio_no_duplica_la_entrada()
    {
        var id = await AddCountedProductAsync();
        var request = Guid.NewGuid();
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ApiAssert.OkAsync(ReceiveAsync(request, (id, "4")))));
        Assert.Single(responses.Select(response => (long)response["id"]!).Distinct());
        Assert.Equal("4", await StockAsync(id));
    }

    [Fact]
    public async Task Entradas_simultaneas_de_un_producto_en_cero_suman_todas()
    {
        var id = await AddCountedProductAsync();
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => ApiAssert.OkAsync(ReceiveAsync(Guid.NewGuid(), (id, "3")))));
        Assert.Equal("30", await StockAsync(id));
        Assert.Equal(30m, await api.WithDbAsync(db => db.StockMovements.Where(movement => movement.ProductId == id).SumAsync(movement => movement.Quantity)));
        Assert.Equal(30m, await api.WithDbAsync(db => db.StockMovements.Where(movement => movement.ProductId == id).MaxAsync(movement => movement.BalanceAfter)));
    }

    [Fact]
    public async Task Si_una_linea_no_es_valida_no_se_guarda_ninguna()
    {
        var valid = await AddCountedProductAsync();
        var inactive = await AddProductAsync(isActive: false);
        var whole = await AddCountedProductAsync();
        var problem = await ApiAssert.ProblemAsync(ReceiveAsync(Guid.NewGuid(), (valid, "5"), (inactive, "1"), (whole, "1.5"), (int.MaxValue, "1")), HttpStatusCode.UnprocessableEntity, "receipt_rejected");
        Assert.Equal(["lines[1].productId", "lines[2].quantity", "lines[3].productId"], problem["errors"]!.AsObject().Select(error => error.Key).Order());
        Assert.Equal("0", await StockAsync(valid));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("1.0001")]
    [InlineData("mucho")]
    public async Task Rechaza_cantidades_que_no_son_validas(string quantity)
    {
        var id = await AddCountedProductAsync(allowsFractions: true);
        await ApiAssert.ProblemAsync(ReceiveAsync(Guid.NewGuid(), (id, quantity)), HttpStatusCode.UnprocessableEntity, "receipt_rejected");
    }

    [Fact]
    public async Task Rechaza_entradas_vacias_repetidas_o_sin_identificador()
    {
        var id = await AddProductAsync();
        await ApiAssert.ProblemAsync(ReceiveAsync(Guid.NewGuid()), HttpStatusCode.BadRequest, "invalid_receipt");
        await ApiAssert.ProblemAsync(ReceiveAsync(Guid.NewGuid(), (id, "1"), (id, "2")), HttpStatusCode.BadRequest, "invalid_receipt");
        await ApiAssert.ProblemAsync(ReceiveAsync(Guid.Empty, (id, "1")), HttpStatusCode.BadRequest, "invalid_receipt");
    }

    [Fact]
    public async Task La_base_impide_stock_negativo_y_movimientos_sin_origen_o_de_otro_producto()
    {
        var id = await AddCountedProductAsync();
        var other = await AddProductAsync();
        await ApiAssert.OkAsync(ReceiveAsync(Guid.NewGuid(), (id, "1")));
        await AssertRejectedAsync("CK_StockBalance_Quantity", $"UPDATE [StockBalance] SET [Quantity] = -1 WHERE [ProductId] = {id}");
        await AssertRejectedAsync("CK_StockMovement_Source", $"UPDATE [StockMovement] SET [GoodsReceiptLineId] = NULL WHERE [ProductId] = {id} AND [Type] = 'recepcion'");
        await AssertRejectedAsync("CK_StockMovement_Source", $"UPDATE [StockMovement] SET [Type] = 'ajuste' WHERE [ProductId] = {id} AND [Type] = 'recepcion'");
        await AssertRejectedAsync("FK_StockMovement_ReceiptLine", $"UPDATE [StockMovement] SET [ProductId] = {other} WHERE [ProductId] = {id} AND [Type] = 'recepcion'");
    }

    [Fact]
    public async Task Con_movimientos_no_se_cambia_la_unidad_del_producto()
    {
        var id = await AddCountedProductAsync();
        await ApiAssert.OkAsync(ReceiveAsync(Guid.NewGuid(), (id, "1")));
        var product = await ApiAssert.OkAsync(_client.GetAsync($"/api/v1/products/{id}", Cancel));
        var body = new { code = (string)product["code"]!, name = "Demo", unitCode = await CatalogData.AddUnitAsync(api), version = (string)product["version"]! };
        await ApiAssert.ProblemAsync(_client.PutAsJsonAsync($"/api/v1/products/{id}", body, Cancel), HttpStatusCode.Conflict, "product_unit_locked");
    }

    [Fact]
    public async Task Filtra_entradas_y_movimientos_por_dia_de_peru_proveedor_y_clase()
    {
        var id = await AddCountedProductAsync();
        var (_, supplierId) = await CatalogData.AddCategoryAndSupplierAsync(api);
        var saved = await ApiAssert.OkAsync(_client.PostAsJsonAsync(Receipts, new { clientRequestId = Guid.NewGuid(), supplierId, lines = new[] { new { productId = id, quantity = "2" } } }, Cancel));
        // 04:59 UTC todavía es el día anterior en Perú; 05:00 UTC ya es el día siguiente.
        await api.WithDbAsync(db => db.Database.ExecuteSqlAsync($"UPDATE [GoodsReceipt] SET [ReceivedAt] = '2024-03-11T04:59:59' WHERE [Id] = {(long)saved["id"]!}", Cancel));
        await ApiAssert.OkAsync(_client.PostAsJsonAsync(Receipts, new { clientRequestId = Guid.NewGuid(), supplierId, lines = new[] { new { productId = id, quantity = "3" } } }, Cancel));

        Assert.Equal(2, await CountAsync($"goods-receipts?supplierId={supplierId}"));
        Assert.Equal(1, await CountAsync($"goods-receipts?supplierId={supplierId}&from=2024-03-10&to=2024-03-10"));
        Assert.Equal(0, await CountAsync($"goods-receipts?supplierId={supplierId}&from=2024-03-11&to=2024-03-12"));
        Assert.Equal(1, await CountAsync($"goods-receipts?supplierId={supplierId}&from=2024-03-11"));

        var today = DateOnly.FromDateTime(DateTime.UtcNow + PeruTime.Offset);
        var (from, to) = ($"{today.AddDays(-1):yyyy-MM-dd}", $"{today.AddDays(1):yyyy-MM-dd}");
        Assert.Equal(3, await CountAsync($"stock-movements?productId={id}&from={from}&to={to}"));
        Assert.Equal(2, await CountAsync($"stock-movements?productId={id}&from={from}&to={to}&kind=recepcion"));
        Assert.Equal(0, await CountAsync($"stock-movements?productId={id}&to=2024-03-10"));
        var page = await ApiAssert.OkAsync(_client.GetAsync($"/api/v1/stock-movements?productId={id}&from={from}&page=2&pageSize=2", Cancel));
        Assert.Equal((3, 1), ((int)page["total"]!, page["items"]!.AsArray().Count));

        foreach (var list in new[] { "goods-receipts", "stock-movements", "audit-log" })
        {
            var problem = await ApiAssert.ProblemAsync(_client.GetAsync($"/api/v1/{list}?from=2024-03-11&to=2024-03-10&pageSize=0", Cancel), HttpStatusCode.BadRequest, "invalid_query");
            Assert.Equal(["pageSize", "to"], problem["errors"]!.AsObject().Select(error => error.Key).Order());
            await ApiAssert.ProblemAsync(_client.GetAsync($"/api/v1/{list}?to=9999-12-31", Cancel), HttpStatusCode.BadRequest, "invalid_query");
            await ApiAssert.ProblemAsync(_client.GetAsync($"/api/v1/{list}?from=ayer", Cancel), HttpStatusCode.BadRequest, "invalid_request");
        }

        async Task<int> CountAsync(string path) => (int)(await ApiAssert.OkAsync(_client.GetAsync($"/api/v1/{path}", Cancel)))["total"]!;
    }

    [Fact]
    public async Task El_panel_cuenta_lo_que_hay_en_la_base()
    {
        var before = await ApiAssert.OkAsync(_client.GetAsync("/api/v1/dashboard", Cancel));
        var id = await AddCountedProductAsync();
        await ApiAssert.OkAsync(ReceiveAsync(Guid.NewGuid(), (id, "7")));
        var after = await ApiAssert.OkAsync(_client.GetAsync("/api/v1/dashboard", Cancel));
        // Otras pruebas comparten la base, así que se comprueba el aumento mínimo y la coherencia interna.
        Assert.True((int)after["stock"]!["inStock"]! > (int)before["stock"]!["inStock"]!);
        Assert.True((int)after["receipts"]!["last30Days"]! > (int)before["receipts"]!["last30Days"]!);
        Assert.Equal(12, after["weeks"]!.AsArray().Count);
        Assert.True((int)after["weeks"]![11]!["receipts"]! > 0);
    }

    [Fact]
    public async Task Administra_categorias_proveedores_y_unidades()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await ApiAssert.OkAsync(_client.PostAsJsonAsync("/api/v1/categories", new { name = $"Café {suffix}" }, Cancel));
        await ApiAssert.ProblemAsync(_client.PostAsJsonAsync("/api/v1/categories", new { name = $"CAFÉ {suffix}" }, Cancel), HttpStatusCode.Conflict, "category_name_exists");
        Assert.Equal($"Té {suffix}", (string?)(await ApiAssert.OkAsync(_client.PutAsJsonAsync($"/api/v1/categories/{category["id"]}", new { name = $" Té  {suffix} " }, Cancel)))["name"]);

        var supplier = await ApiAssert.OkAsync(_client.PostAsJsonAsync("/api/v1/suppliers", new { name = $"Prov {suffix}", leadTimeDays = 2 }, Cancel));
        await ApiAssert.ProblemAsync(_client.PostAsJsonAsync("/api/v1/suppliers", new { name = $"Prov {suffix}" }, Cancel), HttpStatusCode.Conflict, "supplier_name_exists");
        await ApiAssert.ProblemAsync(_client.PutAsJsonAsync($"/api/v1/suppliers/{supplier["id"]}", new { name = "X", leadTimeDays = -1 }, Cancel), HttpStatusCode.BadRequest, "invalid_supplier");

        var unit = new { code = $"u{suffix}", name = "Balde", symbol = "bal", allowsFractions = true };
        await ApiAssert.OkAsync(_client.PostAsJsonAsync("/api/v1/units", unit, Cancel));
        await ApiAssert.ProblemAsync(_client.PostAsJsonAsync("/api/v1/units", unit, Cancel), HttpStatusCode.Conflict, "unit_code_exists");
        Assert.False((bool)(await ApiAssert.OkAsync(_client.PutAsJsonAsync($"/api/v1/units/{unit.code}", new { name = "Balde", symbol = "bal", allowsFractions = false }, Cancel)))["allowsFractions"]!);
    }

    private Task<int> AddProductAsync(bool allowsFractions = false, bool isActive = true) => CatalogData.AddProductAsync(api, allowsFractions, isActive);

    /// <summary>Producto con carga inicial en cero: sin ella está «Sin dato» y no admite entradas.</summary>
    private async Task<int> AddCountedProductAsync(bool allowsFractions = false)
    {
        var id = await AddProductAsync(allowsFractions);
        await CatalogData.LoadStockAsync(api, _client, "0", id);
        return id;
    }

    private Task<HttpResponseMessage> ReceiveAsync(Guid clientRequestId, params (int ProductId, string Quantity)[] lines) =>
        _client.PostAsJsonAsync(Receipts, new { clientRequestId, lines = lines.Select(line => new { productId = line.ProductId, quantity = line.Quantity }) }, Cancel);

    private async Task<string?> StockAsync(int productId)
    {
        var catalog = await ApiAssert.OkAsync(_client.GetAsync("/api/v1/inventory/catalog", Cancel));
        return (string?)catalog["stock"]!.AsArray().SingleOrDefault(stock => (int)stock!["productId"]! == productId)?["quantity"];
    }

    private async Task AssertRejectedAsync(string constraint, FormattableString sql)
    {
        var exception = await Assert.ThrowsAsync<SqlException>(() => api.WithDbAsync(db => db.Database.ExecuteSqlAsync(sql, Cancel)));
        Assert.Equal(547, exception.Number);
        Assert.Contains(constraint, exception.Message, StringComparison.Ordinal);
    }
}
