using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using MarketDunas.Api.Modules.Catalog;
using MarketDunas.Api.Modules.Forecasting;
using MarketDunas.Api.Modules.Suggestions;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Tests;

public sealed class SuggestionApiTests(TestApi api)
{
    private const string Suggestions = "/api/v1/purchase-suggestions";
    private readonly HttpClient _client = api.CreateAdminClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sin_motor_guarda_la_solicitud_sin_inventar_cantidad_y_registra_la_decision()
    {
        var suggestion = await RequestAsync(await CatalogData.AddProductAsync(api));
        Assert.Null(suggestion["suggestedQuantity"]);
        Assert.Null(suggestion["stockAtCalculation"]);
        Assert.Null(suggestion["forecast"]);
        Assert.Equal(PurchaseSuggestion.NoForecast, (string?)suggestion["unavailableReason"]);

        var url = $"{Suggestions}/{suggestion["id"]}/decision";
        await ApiAssert.ProblemAsync(_client.PostAsJsonAsync(url, new { decision = "aceptada" }, Cancel), HttpStatusCode.UnprocessableEntity, "nothing_to_accept");
        await ApiAssert.ProblemAsync(_client.PostAsJsonAsync(url, new { decision = "modificada", finalQuantity = "1.5" }, Cancel), HttpStatusCode.BadRequest, "invalid_decision");
        await ApiAssert.ProblemAsync(_client.PostAsJsonAsync(url, new { decision = "comprar" }, Cancel), HttpStatusCode.BadRequest, "invalid_decision");
        var decided = await ApiAssert.OkAsync(_client.PostAsJsonAsync(url, new { decision = "modificada", finalQuantity = "24", note = "Feriado" }, Cancel));
        Assert.Equal("24", (string?)decided["decision"]!["finalQuantity"]);
        await ApiAssert.ProblemAsync(_client.PostAsJsonAsync(url, new { decision = "rechazada" }, Cancel), HttpStatusCode.Conflict, "already_decided");

        var history = await ApiAssert.OkAsync(_client.GetAsync($"{Suggestions}?decided=true&pageSize=200", Cancel));
        Assert.Contains(history["items"]!.AsArray(), item => (long)item!["id"]! == (long)suggestion["id"]!);
    }

    [Fact]
    public async Task Con_un_pronostico_lo_enlaza_pero_no_calcula_la_cantidad()
    {
        var productId = await CatalogData.AddProductAsync(api);
        // Datos sintéticos de esta prueba: comprueban el contrato, no la calidad de un modelo.
        await api.WithDbAsync(async db =>
        {
            var run = new ForecastRun { ModelName = "prueba", ModelVersion = "0", DataFrom = new(2026, 1, 1), DataTo = new(2026, 1, 31), GeneratedAt = DateTime.UtcNow, Status = ForecastRun.Completed };
            run.Forecasts.Add(new DemandForecast { ProductId = productId, PeriodStart = new(2026, 2, 1), PeriodEnd = new(2026, 2, 7), PredictedQuantity = 12.5m });
            run.Metrics.Add(new ForecastMetric { Name = "MAPE", Value = 10.25m });
            db.ForecastRuns.Add(run);
            await db.SaveChangesAsync(Cancel);
        });

        var status = await ApiAssert.OkAsync(_client.GetAsync("/api/v1/forecasts/status", Cancel));
        Assert.Equal("available", (string?)status["status"]);
        Assert.Equal("10.25", (string?)status["metrics"]![0]!["value"]);
        var suggestion = await RequestAsync(productId);
        Assert.Equal("12.5", (string?)suggestion["forecast"]!["predictedQuantity"]);
        Assert.Equal(PurchaseSuggestion.NoRule, (string?)suggestion["unavailableReason"]);
        Assert.Null(suggestion["suggestedQuantity"]);
    }

    [Fact]
    public async Task Repetir_la_solicitud_no_la_duplica_y_rechaza_productos_inactivos()
    {
        var productId = await CatalogData.AddProductAsync(api);
        var body = new { clientRequestId = Guid.NewGuid(), productIds = new[] { productId } };
        var first = await ApiAssert.OkAsync(_client.PostAsJsonAsync($"{Suggestions}/requests", body, Cancel));
        var second = await ApiAssert.OkAsync(_client.PostAsJsonAsync($"{Suggestions}/requests", body, Cancel));
        Assert.Equal((long)first["requestId"]!, (long)second["requestId"]!);
        Assert.Equal(1, await api.WithDbAsync(db => db.PurchaseSuggestions.CountAsync(suggestion => suggestion.ProductId == productId)));

        var inactive = await CatalogData.AddProductAsync(api, isActive: false);
        await ApiAssert.ProblemAsync(
            _client.PostAsJsonAsync($"{Suggestions}/requests", new { clientRequestId = Guid.NewGuid(), productIds = new[] { inactive } }, Cancel), HttpStatusCode.UnprocessableEntity, "unknown_reference");
    }

    [Fact]
    public async Task Pagina_busca_y_ordena_mas_de_200_sugerencias_en_el_servidor()
    {
        const int Count = 205;
        var mark = $"ZQ{Guid.NewGuid():N}"[..10];
        var barcode = $"{Random.Shared.NextInt64(1_000_000_000_000, 9_999_999_999_999)}55";
        var unit = await CatalogData.AddUnitAsync(api);
        var ids = await api.WithDbAsync(async db =>
        {
            var products = Enumerable.Range(0, Count).Select(index => new Product { Code = CatalogData.NewCode(), Name = $"Café {mark} {index:000}", UnitCode = unit }).ToList();
            products[7].Barcodes.Add(new ProductBarcode { Code = barcode });
            db.Products.AddRange(products);
            await db.SaveChangesAsync(Cancel);
            return products.ConvertAll(product => product.Id);
        });
        foreach (var chunk in ids.Chunk(200))
        {
            await ApiAssert.OkAsync(_client.PostAsJsonAsync($"{Suggestions}/requests", new { clientRequestId = Guid.NewGuid(), productIds = chunk }, Cancel));
        }

        var seen = new List<int>();
        for (var page = 1; page <= 5; page++)
        {
            var result = await ApiAssert.OkAsync(_client.GetAsync($"{Suggestions}?decided=false&search=cafe%20{mark}&sort=name&page={page}&pageSize=50", Cancel));
            Assert.Equal((Count, page, 50), ((int)result["total"]!, (int)result["page"]!, (int)result["pageSize"]!));
            seen.AddRange(Products(result));
        }

        Assert.Equal(ids, seen);
        Assert.Equal(ids[^1], Products(await ApiAssert.OkAsync(_client.GetAsync($"{Suggestions}?search={mark}&sort=-name&pageSize=1", Cancel))).Single());
        var newest = (await ApiAssert.OkAsync(_client.GetAsync($"{Suggestions}?search={mark}&pageSize=200", Cancel)))["items"]!.AsArray().Select(item => (long)item!["id"]!).ToList();
        Assert.Equal(newest.OrderDescending(), newest);
        var match = (await ApiAssert.OkAsync(_client.GetAsync($"{Suggestions}?search={barcode}", Cancel)))["items"]!.AsArray().Single()!;
        Assert.Equal(ids[7], (int)match["productId"]!);
        await ApiAssert.ProblemAsync(_client.GetAsync($"{Suggestions}?sort=precio", Cancel), HttpStatusCode.BadRequest, "invalid_query");

        // El índice de lo pendiente no tiene límite y deja de incluir lo decidido.
        var one = await ApiAssert.OkAsync(_client.GetAsync($"{Suggestions}/{match["id"]}", Cancel));
        Assert.Equal(ids[7], (int)one["productId"]!);
        Assert.Empty(ids.Except(await PendingAsync()));
        await ApiAssert.OkAsync(_client.PostAsJsonAsync($"{Suggestions}/{match["id"]}/decision", new { decision = "rechazada" }, Cancel));
        Assert.DoesNotContain(ids[7], await PendingAsync());
        await ApiAssert.ProblemAsync(_client.GetAsync($"{Suggestions}/999999999", Cancel), HttpStatusCode.NotFound, "suggestion_not_found");

        static IEnumerable<int> Products(JsonNode page) => page["items"]!.AsArray().Select(item => (int)item!["productId"]!);
        async Task<List<int>> PendingAsync() => [.. (await ApiAssert.OkAsync(_client.GetAsync($"{Suggestions}/pending", Cancel))).AsArray().Select(item => (int)item!["productId"]!)];
    }

    private async Task<JsonNode> RequestAsync(int productId)
    {
        await ApiAssert.OkAsync(_client.PostAsJsonAsync($"{Suggestions}/requests", new { clientRequestId = Guid.NewGuid(), productIds = new[] { productId } }, Cancel));
        var pending = await ApiAssert.OkAsync(_client.GetAsync($"{Suggestions}?decided=false&pageSize=200", Cancel));
        return pending["items"]!.AsArray().Single(item => (int)item!["productId"]! == productId)!;
    }
}
