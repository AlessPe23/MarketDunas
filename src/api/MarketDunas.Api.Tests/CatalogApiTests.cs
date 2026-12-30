using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MarketDunas.Api.Tests;

public sealed class CatalogApiTests(TestApi api)
{
    private const string Products = "/api/v1/products";
    private readonly HttpClient _client = api.CreateAdminClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Crea_y_consulta_un_producto_con_importes_exactos_como_texto()
    {
        var unit = await CatalogData.AddUnitAsync(api);
        var (categoryId, supplierId) = await CatalogData.AddCategoryAndSupplierAsync(api);
        var code = CatalogData.NewCode();

        // La unidad se envía en mayúsculas y vuelve como está guardada, porque el frontend las distingue.
        var response = await _client.PostAsJsonAsync(Products, new
        {
            code = $" {code} ",
            name = "Arroz Demo",
            brand = "  ",
            categoryId,
            unitCode = unit.ToUpperInvariant(),
            supplierId,
            salePrice = "9999999999999999.99",
        }, Cancel);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync(response);
        Assert.Equal(created.ToJsonString(), (await ReadAsync(await _client.GetAsync(response.Headers.Location, Cancel))).ToJsonString());
        Assert.Equal(code, (string?)created["code"]);
        Assert.Equal(unit, (string?)created["unitCode"]);
        Assert.Equal("9999999999999999.99", (string?)created["salePrice"]);
        Assert.Null(created["purchasePrice"]);
        Assert.Null(created["brand"]);
        Assert.True((bool?)created["isActive"]);
    }

    [Fact]
    public async Task Rechaza_un_codigo_repetido_sin_distinguir_mayusculas()
    {
        var product = await CreateAsync();
        var response = await _client.PostAsJsonAsync(Products, Body(((string)product["code"]!).ToLowerInvariant(), (string)product["unitCode"]!), Cancel);
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "product_code_exists");
    }

    [Fact]
    public async Task Informa_todos_los_campos_invalidos_y_no_redondea_precios()
    {
        var response = await _client.PostAsJsonAsync(Products, new { code = " ", name = new string('x', 151), salePrice = "1.005", purchasePrice = "-1" }, Cancel);
        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "invalid_product");
        Assert.Equal(["code", "name", "purchasePrice", "salePrice", "unitCode"], problem["errors"]!.AsObject().Select(error => error.Key).Order());
    }

    [Theory]
    [InlineData("""{"code":"DEMO-X","name":"Demo","unitCode":"und","salePrice":2.5}""")]
    [InlineData("""{"code":"DEMO-X","name":"Demo","unitCode":"und","taxCategoryCode":"10"}""")]
    [InlineData("""{"code":""")]
    public async Task Rechaza_precios_numericos_campos_desconocidos_y_json_invalido(string json)
    {
        var response = await _client.PostAsync(Products, new StringContent(json, Encoding.UTF8, "application/json"), Cancel);
        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "invalid_request");
    }

    [Fact]
    public async Task Rechaza_referencias_inexistentes()
    {
        var response = await _client.PostAsJsonAsync(Products, new { code = CatalogData.NewCode(), name = "Demo", unitCode = "nada", categoryId = -1, supplierId = -1 }, Cancel);
        var problem = await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "unknown_reference");
        Assert.Equal(["categoryId", "supplierId", "unitCode"], problem["errors"]!.AsObject().Select(error => error.Key).Order());
    }

    [Fact]
    public async Task Edita_con_la_version_vigente_y_rechaza_una_anterior_aunque_no_cambie_nada()
    {
        var product = await CreateAsync();
        var url = $"{Products}/{product["id"]}";
        var edit = Body((string)product["code"]!, (string)product["unitCode"]!, name: "Nombre nuevo", version: (string)product["version"]!);

        var updated = await _client.PutAsJsonAsync(url, edit, Cancel);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("Nombre nuevo", (string?)(await ReadAsync(updated))["name"]);

        await AssertProblemAsync(await _client.PutAsJsonAsync(url, edit, Cancel), HttpStatusCode.Conflict, "product_changed");
        await AssertProblemAsync(await _client.PutAsJsonAsync(url, Body("X", "und"), Cancel), HttpStatusCode.BadRequest, "invalid_product");
    }

    [Fact]
    public async Task Dos_ediciones_simultaneas_no_se_pisan()
    {
        var product = await CreateAsync();
        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => _client.PutAsJsonAsync(
            $"{Products}/{product["id"]}",
            Body((string)product["code"]!, (string)product["unitCode"]!, name: $"Edición {index}", version: (string)product["version"]!), Cancel)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Desactivar_conserva_el_producto_y_lo_retira_de_la_pantalla_de_inventario()
    {
        var product = await CreateAsync();
        var id = (int)product["id"]!;
        Assert.Contains(id, await CatalogIdsAsync());

        var inactive = await ReadAsync(await _client.PostAsJsonAsync($"{Products}/{id}/deactivate", new { version = (string)product["version"]! }, Cancel));
        Assert.False((bool?)inactive["isActive"]);
        Assert.DoesNotContain(id, await CatalogIdsAsync());
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{Products}/{id}", Cancel)).StatusCode);
        var everything = await ReadAsync(await _client.GetAsync("/api/v1/inventory/catalog?includeInactive=true", Cancel));
        Assert.Contains(everything["products"]!.AsArray(), item => (int)item!["id"]! == id && !(bool)item["isActive"]!);

        var active = await ReadAsync(await _client.PostAsJsonAsync($"{Products}/{id}/activate", new { version = (string)inactive["version"]! }, Cancel));
        Assert.True((bool?)active["isActive"]);
    }

    [Fact]
    public async Task El_catalogo_tiene_la_forma_del_frontend_y_no_simula_existencias()
    {
        var product = await CreateAsync();
        var catalog = await ReadAsync(await _client.GetAsync("/api/v1/inventory/catalog", Cancel));

        Assert.Equal(["units", "categories", "suppliers", "products", "stock"], catalog.AsObject().Select(property => property.Key));
        Assert.DoesNotContain(catalog["stock"]!.AsArray(), stock => (int)stock!["productId"]! == (int)product["id"]!);
        var item = catalog["products"]!.AsArray().Single(candidate => (int)candidate!["id"]! == (int)product["id"]!)!;
        Assert.Equal(
            ["id", "code", "name", "brand", "presentation", "categoryId", "unitCode", "supplierId", "purchasePrice", "salePrice", "isActive", "version"],
            item.AsObject().Select(property => property.Key));
        Assert.Equal(JsonValueKind.String, item["salePrice"]!.GetValueKind());
        Assert.Contains(catalog["units"]!.AsArray(), unit => (string?)unit!["code"] == (string?)product["unitCode"]);
    }

    [Fact]
    public async Task Filtra_busca_sin_tildes_ordena_y_pagina()
    {
        var unit = await CatalogData.AddUnitAsync(api);
        var (categoryId, _) = await CatalogData.AddCategoryAndSupplierAsync(api);
        foreach (var name in new[] { "Té 100%", "Café B", "Café A" })
        {
            var body = new { code = CatalogData.NewCode(), name, unitCode = unit, categoryId };
            (await _client.PostAsJsonAsync(Products, body, Cancel)).EnsureSuccessStatusCode();
        }

        Assert.Equal(["Café B", "Café A"], await NamesAsync($"categoryId={categoryId}&search=CAFE&sort=-name"));
        Assert.Equal(["Té 100%"], await NamesAsync($"categoryId={categoryId}&search=%25"));
        Assert.Equal(["Té 100%"], await NamesAsync($"categoryId={categoryId}&page=2&pageSize=2"));
        Assert.Empty(await NamesAsync($"categoryId={categoryId}&isActive=false"));
        await AssertProblemAsync(await _client.GetAsync($"{Products}?pageSize=0&sort=price", Cancel), HttpStatusCode.BadRequest, "invalid_query");
        await AssertProblemAsync(await _client.GetAsync($"{Products}?page=2147483647", Cancel), HttpStatusCode.BadRequest, "invalid_query");
    }

    [Fact]
    public async Task Expone_las_listas_de_apoyo()
    {
        var unit = await CatalogData.AddUnitAsync(api);
        var (categoryId, supplierId) = await CatalogData.AddCategoryAndSupplierAsync(api);

        Assert.Contains((await ReadAsync(await _client.GetAsync("/api/v1/units", Cancel))).AsArray(), item => (string?)item!["code"] == unit);
        Assert.Contains((await ReadAsync(await _client.GetAsync("/api/v1/categories", Cancel))).AsArray(), item => (int)item!["id"]! == categoryId);
        Assert.Contains((await ReadAsync(await _client.GetAsync("/api/v1/suppliers", Cancel))).AsArray(), item => (int)item!["id"]! == supplierId);
    }

    [Fact]
    public async Task Responde_no_encontrado_con_un_codigo_estable()
    {
        await AssertProblemAsync(await _client.GetAsync($"{Products}/2147483647", Cancel), HttpStatusCode.NotFound, "product_not_found");
        await AssertProblemAsync(await _client.GetAsync("/api/v1/purchase-orders", Cancel), HttpStatusCode.NotFound, "not_found");
    }

    private static object Body(string code, string unitCode, string name = "Producto Demo", string? version = null) =>
        new { code, name, unitCode, salePrice = "2.50", version };

    private async Task<JsonNode> CreateAsync()
    {
        var response = await _client.PostAsJsonAsync(Products, Body(CatalogData.NewCode(), await CatalogData.AddUnitAsync(api)), Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync(response);
    }

    private async Task<IEnumerable<int>> CatalogIdsAsync() =>
        (await ReadAsync(await _client.GetAsync("/api/v1/inventory/catalog", Cancel)))["products"]!.AsArray().Select(item => (int)item!["id"]!);

    private async Task<IEnumerable<string>> NamesAsync(string query) =>
        (await ReadAsync(await _client.GetAsync($"{Products}?{query}", Cancel)))["items"]!.AsArray().Select(item => (string)item!["name"]!);

    private static async Task<JsonNode> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonNode.Parse(text)!;
    }

    private static async Task<JsonNode> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(status == response.StatusCode, $"{response.StatusCode}: {text}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = JsonNode.Parse(text)!;
        Assert.Equal(code, (string?)problem["code"]);
        return problem;
    }
}
