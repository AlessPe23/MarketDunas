using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Inventory;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace MarketDunas.Api.Tests;

/// <summary>D11: carga inicial, conteos, mermas y correcciones, con solicitante y autorizador distintos.</summary>
public sealed class StockAdjustmentApiTests(TestApi api) : IAsyncLifetime
{
    private const string Path = "/api/v1/stock-adjustments";
    private readonly HttpClient _requester = api.CreateAdminClient();
    private HttpClient _authorizer = null!;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _authorizer = await api.AuthorizerAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // Carga inicial

    [Fact]
    public async Task La_carga_inicial_crea_existencias_y_movimientos_solo_al_autorizarse()
    {
        var (counted, zero, uncounted) = (await AddProductAsync(allowsFractions: true), await AddProductAsync(), await AddProductAsync());
        var id = await DraftAsync("carga_inicial");
        await LineAsync(id, counted, new { countedQuantity = "12.5" });
        await LineAsync(id, zero, new { countedQuantity = "0" });
        await SubmitAsync(id);
        Assert.Null(await StockAsync(counted));

        var detail = await AuthorizeAsync(id);
        Assert.Equal("ejecutada", (string?)detail["request"]!["status"]);
        Assert.Equal("12.5", await StockAsync(counted));
        Assert.Equal("0", await StockAsync(zero));
        Assert.Null(await StockAsync(uncounted));
        var line = Line(detail, counted);
        Assert.Null((string?)line["registeredQuantity"]);
        Assert.Equal(("12.5", "12.5"), ((string?)line["correctedQuantity"], (string?)line["difference"]));
        Assert.Equal(("0", "12.5"), ((string?)line["movement"]!["balanceBefore"], (string?)line["movement"]!["balanceAfter"]));

        var movement = Assert.Single(await MovementsAsync(zero));
        Assert.Equal(("carga_inicial", "0", id), ((string?)movement!["type"], (string?)movement["quantity"], (long)movement["stockAdjustmentId"]!));
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task Un_producto_recibe_una_sola_carga_inicial_y_no_si_tiene_movimientos()
    {
        var loaded = await AddLoadedAsync("3");
        var id = await DraftAsync("carga_inicial");
        await ProblemAsync(PutLineAsync(id, loaded, new { countedQuantity = "9" }), HttpStatusCode.UnprocessableEntity, "already_loaded");

        // Dos solicitudes pendientes con un producto en común: la segunda falla completa.
        var (shared, other) = (await AddProductAsync(), await AddProductAsync());
        var first = await PendingAsync("carga_inicial", (shared, new { countedQuantity = "1" }));
        var second = await PendingAsync("carga_inicial", (shared, new { countedQuantity = "2" }), (other, new { countedQuantity = "2" }));
        await AuthorizeAsync(first);
        var problem = await ProblemAsync(DecideAsync(second, "authorize"), HttpStatusCode.Conflict, "already_loaded");
        Assert.Equal($"products[{shared}]", Assert.Single(problem["errors"]!.AsObject()).Key);
        Assert.Equal("1", await StockAsync(shared));
        Assert.Null(await StockAsync(other));
        Assert.Equal("pendiente", await StatusAsync(second));
    }

    [Fact]
    public async Task Dos_cargas_iniciales_simultaneas_solo_aplican_una()
    {
        var product = await AddProductAsync();
        var (a, b) = (await PendingAsync("carga_inicial", (product, new { countedQuantity = "1" })), await PendingAsync("carga_inicial", (product, new { countedQuantity = "2" })));
        var results = await Task.WhenAll(DecideAsync(a, "authorize"), DecideAsync(b, "authorize"));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], results.Select(result => result.StatusCode).Order());
        Assert.Single(await MovementsAsync(product));
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task La_carga_inicial_exige_planilla_y_producto_activo()
    {
        await ProblemAsync(CreateAsync("carga_inicial", document: "  "), HttpStatusCode.BadRequest, "invalid_adjustment");
        var id = await DraftAsync("carga_inicial");
        await ProblemAsync(PutLineAsync(id, await CatalogData.AddProductAsync(api, isActive: false), new { countedQuantity = "1" }), HttpStatusCode.UnprocessableEntity, "inactive_product");
        await ProblemAsync(_requester.PostAsync($"{Path}/{id}/submit", null, Cancel), HttpStatusCode.UnprocessableEntity, "empty_adjustment");
    }

    // Cantidades de cada operación (tabla del diseño)

    [Theory]
    [InlineData("diferencia_conteo", "20", "17", "17", "-3")]
    [InlineData("diferencia_conteo", "20", "23", "23", "3")]
    [InlineData("merma", "20", "4", "16", "-4")]
    [InlineData("deterioro", "10", "2.5", "7.5", "-2.5")]
    public async Task Lo_contado_y_lo_perdido_no_se_confunden(string reason, string stock, string written, string corrected, string difference)
    {
        var product = await AddLoadedAsync(stock, allowsFractions: true);
        object body = reason == "diferencia_conteo" ? new { countedQuantity = written } : new { lostQuantity = written };
        var id = await PendingAsync(reason, (product, body));
        Assert.Equal(stock, await StockAsync(product));
        var line = Line(await AuthorizeAsync(id), product);
        Assert.Equal((stock, corrected, difference), ((string?)line["registeredQuantity"], (string?)line["correctedQuantity"], (string?)line["difference"]));
        Assert.Equal(corrected, await StockAsync(product));
        var movement = (await MovementsAsync(product))[0]!;
        Assert.Equal(("ajuste", reason, difference), ((string?)movement["type"], (string?)movement["reason"], (string?)movement["quantity"]));
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task Rechaza_el_campo_de_otra_operacion_y_cantidades_no_validas()
    {
        var product = await AddLoadedAsync("20");
        var loss = await DraftAsync("merma");
        Assert.Contains("countedQuantity", (await ProblemAsync(PutLineAsync(loss, product, new { lostQuantity = "4", countedQuantity = "16" }), HttpStatusCode.BadRequest, "invalid_adjustment"))["errors"]!.AsObject().Select(error => error.Key));
        foreach (var quantity in new[] { "0", "-1", "1.5", "1.0001", "x" })
        {
            await ProblemAsync(PutLineAsync(loss, product, new { lostQuantity = quantity }), HttpStatusCode.BadRequest, "invalid_adjustment");
        }

        await ProblemAsync(PutLineAsync(loss, product, new { lostQuantity = "21" }), HttpStatusCode.UnprocessableEntity, "insufficient_stock");
        await ProblemAsync(PutLineAsync(loss, product, new { lostQuantity = "1", observedAt = DateTimeOffset.UtcNow.AddMinutes(5) }), HttpStatusCode.BadRequest, "invalid_adjustment");
        await ProblemAsync(PutLineAsync(loss, await AddProductAsync(), new { lostQuantity = "1" }), HttpStatusCode.UnprocessableEntity, "no_initial_load");
    }

    [Fact]
    public async Task Una_diferencia_de_conteo_nunca_figura_como_merma()
    {
        var product = await AddLoadedAsync("20");
        await AuthorizeAsync(await PendingAsync("diferencia_conteo", (product, new { countedQuantity = "15" })));
        Assert.Single(await DifferencesAsync("diferencia_conteo", product));
        Assert.Empty(await DifferencesAsync("merma", product));
        Assert.Empty(await DifferencesAsync("deterioro", product));
        // Una pérdida exige explicar qué se halló.
        await ProblemAsync(CreateAsync("merma", notes: " "), HttpStatusCode.BadRequest, "invalid_adjustment");
        await ProblemAsync(CreateAsync("deterioro"), HttpStatusCode.BadRequest, "invalid_adjustment");
    }

    [Fact]
    public async Task Un_conteo_sin_diferencia_queda_registrado_y_no_genera_movimiento()
    {
        var product = await AddLoadedAsync("8");
        var line = Line(await AuthorizeAsync(await PendingAsync("diferencia_conteo", (product, new { countedQuantity = "8" }))), product);
        Assert.Equal("0", (string?)line["difference"]);
        Assert.Null(line["movement"]);
        Assert.Single(await MovementsAsync(product));
    }

    // Error de registro

    [Fact]
    public async Task Corrige_una_entrada_de_mas_sin_tocar_el_movimiento_original()
    {
        var product = await AddLoadedAsync("20");
        await ReceiveAsync(product, "50");
        var original = (await MovementsAsync(product))[0]!.ToJsonString();
        var originalId = await LastMovementAsync(product);
        await AuthorizeAsync(await PendingAsync("merma", (product, new { lostQuantity = "2" })));
        Assert.Equal("68", await StockAsync(product));

        var line = Line(await AuthorizeAsync(await PendingAsync("error_registro", (product, new { correctQuantity = "5", correctedMovementId = originalId }))), product);
        Assert.Equal(("68", "23", "-45"), ((string?)line["registeredQuantity"], (string?)line["correctedQuantity"], (string?)line["difference"]));
        Assert.Equal(("50", "5"), ((string?)line["correction"]!["recordedQuantity"], (string?)line["correction"]!["correctQuantity"]));
        Assert.Equal("23", await StockAsync(product));
        var movements = await MovementsAsync(product);
        Assert.Equal(["-45", "-2", "50", "20"], movements.Select(movement => (string)movement!["quantity"]!));
        Assert.Equal(originalId, (long)movements[0]!["correctsMovementId"]!);
        // El original solo cambia en que ahora se sabe quién lo corrige.
        var after = movements[2]!.DeepClone();
        Assert.Equal((long)movements[0]!["id"]!, (long)after["correctedByMovementId"]!);
        after["correctedByMovementId"] = null;
        Assert.Equal(original, after.ToJsonString());
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task Corrige_una_salida_de_mas()
    {
        var product = await AddLoadedAsync("30");
        await AuthorizeAsync(await PendingAsync("merma", (product, new { lostQuantity = "10" })));
        var originalId = await LastMovementAsync(product);
        await ReceiveAsync(product, "6");
        var line = Line(await AuthorizeAsync(await PendingAsync("error_registro", (product, new { correctQuantity = "1", correctedMovementId = originalId }))), product);
        Assert.Equal(("26", "35", "9", "-1"), ((string?)line["registeredQuantity"], (string?)line["correctedQuantity"], (string?)line["difference"], (string?)line["correction"]!["correctQuantity"]));
        Assert.Equal("35", await StockAsync(product));
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task Corrige_a_cero_y_tambien_una_carga_inicial()
    {
        var product = await AddLoadedAsync("7");
        await ReceiveAsync(product, "4");
        await AuthorizeAsync(await PendingAsync("error_registro", (product, new { correctQuantity = "0", correctedMovementId = await LastMovementAsync(product) })));
        Assert.Equal("7", await StockAsync(product));
        var load = (long)(await MovementsAsync(product)).Last()!["id"]!;
        await AuthorizeAsync(await PendingAsync("error_registro", (product, new { correctQuantity = "9", correctedMovementId = load })));
        Assert.Equal("9", await StockAsync(product));
    }

    [Fact]
    public async Task Cada_movimiento_se_corrige_una_vez_y_un_rechazo_no_la_consume()
    {
        var product = await AddLoadedAsync("0");
        await ReceiveAsync(product, "50");
        var movement = await LastMovementAsync(product);
        var body = new { correctQuantity = "5", correctedMovementId = movement };
        await ProblemAsync(PutLineAsync(await DraftAsync("error_registro"), product, new { correctQuantity = "50", correctedMovementId = movement }), HttpStatusCode.BadRequest, "invalid_adjustment");
        await ApiAssert.OkAsync(DecideAsync(await PendingAsync("error_registro", (product, body)), "reject", "No corresponde"));

        var (a, b) = (await PendingAsync("error_registro", (product, body)), await PendingAsync("error_registro", (product, body)));
        var results = await Task.WhenAll(DecideAsync(a, "authorize"), DecideAsync(b, "authorize"));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], results.Select(result => result.StatusCode).Order());
        Assert.Equal("5", await StockAsync(product));
        // Otra compensación de −45 dejaría el saldo bajo cero: aun así, el mensaje debe decir la causa y no «por debajo de cero».
        const string Message = "Ese movimiento ya se corrigió una vez. Si queda una diferencia, registra un conteo.";
        Assert.Equal(Message, (string?)(await ProblemAsync(Task.FromResult(results.Single(result => !result.IsSuccessStatusCode)), HttpStatusCode.Conflict, "already_corrected"))["title"]);
        Assert.Equal(Message, (string?)(await ProblemAsync(PutLineAsync(await DraftAsync("error_registro"), product, body), HttpStatusCode.UnprocessableEntity, "already_corrected"))["title"]);
        // Una corrección no se corrige: se cuenta.
        await ProblemAsync(PutLineAsync(await DraftAsync("error_registro"), product, new { correctQuantity = "1", correctedMovementId = await LastMovementAsync(product) }), HttpStatusCode.UnprocessableEntity, "not_correctable");
        await AssertReconciledAsync();
    }

    [Theory]
    [InlineData("5")]
    [InlineData("50")]
    public async Task No_corrige_lo_que_un_conteo_posterior_ya_ajusto(string counted)
    {
        var product = await AddLoadedAsync("0");
        await ReceiveAsync(product, "50");
        var pending = await PendingAsync("error_registro", (product, new { correctQuantity = "5", correctedMovementId = await LastMovementAsync(product) }));
        await AuthorizeAsync(await PendingAsync("diferencia_conteo", (product, new { countedQuantity = counted })));
        await ProblemAsync(DecideAsync(pending, "authorize"), HttpStatusCode.Conflict, "already_counted");
        Assert.Equal(counted, await StockAsync(product));
    }

    [Fact]
    public async Task No_corrige_el_movimiento_de_otro_producto()
    {
        var (product, other) = (await AddLoadedAsync("5"), await AddLoadedAsync("5"));
        await ProblemAsync(PutLineAsync(await DraftAsync("error_registro"), product, new { correctQuantity = "1", correctedMovementId = await LastMovementAsync(other) }), HttpStatusCode.BadRequest, "invalid_adjustment");
    }

    // Vigencia del conteo y pérdidas ya contadas

    [Fact]
    public async Task Un_conteo_con_movimientos_posteriores_no_se_ejecuta()
    {
        var (moved, still) = (await AddLoadedAsync("10"), await AddLoadedAsync("10"));
        var id = await PendingAsync("diferencia_conteo", (moved, new { countedQuantity = "9" }), (still, new { countedQuantity = "9" }));
        await ReceiveAsync(moved, "5");
        var problem = await ProblemAsync(DecideAsync(id, "authorize"), HttpStatusCode.Conflict, "count_outdated");
        Assert.Equal($"products[{moved}]", Assert.Single(problem["errors"]!.AsObject()).Key);
        Assert.Equal(("15", "10", "pendiente"), (await StockAsync(moved), await StockAsync(still), await StatusAsync(id)));
        // La bandeja de autorizaciones explica cuál quedó desactualizado.
        var detail = await ApiAssert.OkAsync(_authorizer.GetAsync($"{Path}/{id}", Cancel));
        Assert.NotNull((string?)Line(detail, moved)["problem"]);
        Assert.Null((string?)Line(detail, still)["problem"]);

        await ApiAssert.OkAsync(DecideAsync(id, "reject", "Volver a contar"));
        await AuthorizeAsync(await PendingAsync("diferencia_conteo", (moved, new { countedQuantity = "14" })));
        Assert.Equal("14", await StockAsync(moved));
    }

    [Fact]
    public async Task Detecta_un_movimiento_ocurrido_entre_el_conteo_y_su_anotacion()
    {
        var product = await AddLoadedAsync("10");
        var countedAt = DateTimeOffset.UtcNow;
        await Task.Delay(20, Cancel);
        await ReceiveAsync(product, "5");
        await ProblemAsync(PutLineAsync(await DraftAsync("diferencia_conteo"), product, new { countedQuantity = "10", observedAt = countedAt }), HttpStatusCode.UnprocessableEntity, "count_outdated");
    }

    [Fact]
    public async Task Una_merma_anterior_a_un_conteo_no_se_descuenta_otra_vez()
    {
        var product = await AddLoadedAsync("20");
        var loss = await PendingAsync("merma", (product, new { lostQuantity = "4" }));
        await AuthorizeAsync(await PendingAsync("diferencia_conteo", (product, new { countedQuantity = "16" })));
        await ProblemAsync(DecideAsync(loss, "authorize"), HttpStatusCode.Conflict, "already_counted");
        Assert.Equal("16", await StockAsync(product));
    }

    [Fact]
    public async Task Una_merma_se_aplica_sobre_el_saldo_vigente()
    {
        var product = await AddLoadedAsync("20");
        var loss = await PendingAsync("merma", (product, new { lostQuantity = "4" }));
        await ReceiveAsync(product, "6");
        var line = Line(await AuthorizeAsync(loss), product);
        Assert.Equal(("20", "26", "22"), ((string?)line["registeredQuantity"], (string?)line["movement"]!["balanceBefore"], (string?)line["movement"]!["balanceAfter"]));
        Assert.Equal("22", await StockAsync(product));
    }

    // Autorización, rechazo y responsabilidades

    [Fact]
    public async Task Nadie_decide_su_propia_solicitud_aunque_tenga_ambos_permisos()
    {
        var product = await AddLoadedAsync("5");
        var id = await PendingAsync("merma", (product, new { lostQuantity = "1" }));
        // La cuenta de administración tiene todos los permisos.
        await ProblemAsync(DecideAsync(id, "authorize", client: _requester), HttpStatusCode.Forbidden, "own_request");
        await ProblemAsync(DecideAsync(id, "reject", "x", _requester), HttpStatusCode.Forbidden, "own_request");
        await RejectedByDatabaseAsync("CK_StockAdjustment_Separation", $"UPDATE [StockAdjustment] SET [Status] = 'ejecutada', [DecidedByUserId] = [RequestedByUserId], [DecidedAt] = SYSUTCDATETIME(), [ExecutedAt] = SYSUTCDATETIME() WHERE [Id] = {id}");
        Assert.Equal(("5", "pendiente"), (await StockAsync(product), await StatusAsync(id)));
    }

    [Fact]
    public async Task El_rechazo_exige_observacion_y_no_cambia_nada()
    {
        var product = await AddLoadedAsync("5");
        var id = await PendingAsync("merma", (product, new { lostQuantity = "1" }));
        foreach (var note in new[] { null, "", "   " })
        {
            await ProblemAsync(DecideAsync(id, "reject", note), HttpStatusCode.BadRequest, "invalid_decision");
        }

        await RejectedByDatabaseAsync("CK_StockAdjustment_Status", $"UPDATE [StockAdjustment] SET [Status] = 'rechazada', [DecisionNote] = ' ', [DecidedAt] = SYSUTCDATETIME(), [DecidedByUserId] = (SELECT MAX([Id]) FROM [User]) WHERE [Id] = {id}");
        Assert.Equal("pendiente", await StatusAsync(id));
        var before = await BalanceRowAsync(product);
        var detail = await ApiAssert.OkAsync(DecideAsync(id, "reject", " Falta   evidencia "));
        Assert.Equal(("rechazada", "Falta evidencia"), ((string?)detail["request"]!["status"], (string?)detail["request"]!["decisionNote"]));
        Assert.Equal(before, await BalanceRowAsync(product));
        Assert.Single(await MovementsAsync(product));
        await ProblemAsync(DecideAsync(id, "authorize"), HttpStatusCode.Conflict, "already_decided");
    }

    [Fact]
    public async Task Autorizar_a_la_vez_o_de_nuevo_ejecuta_una_sola_vez()
    {
        var product = await AddLoadedAsync("50");
        var id = await PendingAsync("merma", (product, new { lostQuantity = "4" }));
        var another = (await api.CreateUserAsync(AccessPermissions.AuthorizeInventory)).Client;
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => DecideAsync(id, "authorize", client: index % 2 == 0 ? _authorizer : another)));
        Assert.Single(results, result => result.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, results.Count(result => result.StatusCode == HttpStatusCode.Conflict));
        await ProblemAsync(DecideAsync(id, "authorize"), HttpStatusCode.Conflict, "already_decided");
        Assert.Equal("46", await StockAsync(product));
        Assert.Equal(2, (await MovementsAsync(product)).Count);
    }

    [Fact]
    public async Task Ajustes_simultaneos_se_suman_y_nunca_dejan_stock_negativo()
    {
        var product = await AddLoadedAsync("9");
        var ids = new List<long>();
        for (var index = 0; index < 5; index++)
        {
            ids.Add(await PendingAsync("merma", (product, new { lostQuantity = "4" })));
        }

        var results = await Task.WhenAll(ids.Select(id => DecideAsync(id, "authorize")));
        Assert.Equal(2, results.Count(result => result.IsSuccessStatusCode));
        foreach (var rejected in results.Where(result => !result.IsSuccessStatusCode))
        {
            await ProblemAsync(Task.FromResult(rejected), HttpStatusCode.Conflict, "insufficient_stock");
        }

        Assert.Equal("1", await StockAsync(product));
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task Entradas_y_ajustes_simultaneos_conservan_el_saldo()
    {
        var product = await AddLoadedAsync("100");
        var ids = new List<long>();
        for (var index = 0; index < 5; index++)
        {
            ids.Add(await PendingAsync("merma", (product, new { lostQuantity = "3" })));
        }

        await Task.WhenAll([.. ids.Select(id => (Task)ApiAssert.OkAsync(DecideAsync(id, "authorize"))), .. Enumerable.Range(0, 5).Select(_ => ReceiveAsync(product, "7"))]);
        Assert.Equal("120", await StockAsync(product));
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task Una_entrada_simultanea_a_la_carga_inicial_no_rompe_el_saldo()
    {
        var product = await AddProductAsync();
        var load = await PendingAsync("carga_inicial", (product, new { countedQuantity = "2" }));
        var receipt = _requester.PostAsJsonAsync("/api/v1/goods-receipts", new { clientRequestId = Guid.NewGuid(), lines = new[] { new { productId = product, quantity = "5" } } }, Cancel);
        await Task.WhenAll(ApiAssert.OkAsync(DecideAsync(load, "authorize")), receipt);
        Assert.Equal((await receipt).IsSuccessStatusCode ? "7" : "2", await StockAsync(product));
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task Cada_ruta_exige_su_permiso_y_la_cuenta_vigente()
    {
        var product = await AddLoadedAsync("5");
        var id = await PendingAsync("merma", (product, new { lostQuantity = "1" }));
        var (reader, _, _, _) = await api.CreateUserAsync(AccessPermissions.ReceiveGoods);
        await ProblemAsync(CreateAsync("diferencia_conteo", client: reader), HttpStatusCode.Forbidden, "not_allowed");
        await ProblemAsync(DecideAsync(id, "authorize", client: reader), HttpStatusCode.Forbidden, "not_allowed");
        await ProblemAsync(CreateAsync("diferencia_conteo", client: _authorizer), HttpStatusCode.Forbidden, "not_allowed");
        await ProblemAsync(DecideAsync(id, "authorize", client: api.CreateAppClient()), HttpStatusCode.Unauthorized, "not_authenticated");
        await ProblemAsync(reader.GetAsync("/api/v1/stock-reconciliation", Cancel), HttpStatusCode.Forbidden, "not_allowed");

        // Quitar el permiso o desactivar la cuenta surte efecto en la siguiente petición.
        var (revoked, name, userId, roleId) = await api.CreateUserAsync(AccessPermissions.AuthorizeInventory);
        await ApiAssert.OkAsync(_requester.PutAsJsonAsync($"/api/v1/roles/{roleId}", new { name, permissions = Array.Empty<string>() }, Cancel));
        await ProblemAsync(DecideAsync(id, "authorize", client: revoked), HttpStatusCode.Forbidden, "not_allowed");
        await ApiAssert.OkAsync(_requester.PutAsJsonAsync($"/api/v1/users/{userId}", new { displayName = "x", isActive = false, roleIds = new[] { roleId } }, Cancel));
        await ProblemAsync(DecideAsync(id, "authorize", client: revoked), HttpStatusCode.Unauthorized, "not_authenticated");
        Assert.Equal("5", await StockAsync(product));
    }

    [Fact]
    public async Task El_solicitante_sale_de_la_sesion_y_solo_el_edita_su_borrador()
    {
        await ProblemAsync(_requester.PostAsJsonAsync(Path, new { clientRequestId = Guid.NewGuid(), reason = "diferencia_conteo", requestedByUserId = 1 }, Cancel), HttpStatusCode.BadRequest, "invalid_request");
        var (other, _, otherId, _) = await api.CreateUserAsync(AccessPermissions.AdjustInventory);
        var draft = await ApiAssert.OkAsync(CreateAsync("diferencia_conteo", client: other));
        Assert.Equal(otherId, (int)draft["request"]!["requestedById"]!);
        var id = (long)draft["request"]!["id"]!;
        await ProblemAsync(_requester.GetAsync($"{Path}/{id}", Cancel), HttpStatusCode.NotFound, "adjustment_not_found");
        await ProblemAsync(PutLineAsync(id, await AddLoadedAsync("1"), new { countedQuantity = "1" }), HttpStatusCode.NotFound, "adjustment_not_found");

        await ApiAssert.OkAsync(other.PostAsync($"{Path}/{id}/discard", null, Cancel));
        await ProblemAsync(other.PostAsync($"{Path}/{id}/submit", null, Cancel), HttpStatusCode.Conflict, "adjustment_not_draft");
    }

    [Fact]
    public async Task Repetir_la_creacion_no_duplica_y_una_edicion_vieja_se_rechaza()
    {
        var body = new { clientRequestId = Guid.NewGuid(), reason = "carga_inicial", documentReference = "P-1" };
        var drafts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ApiAssert.OkAsync(_requester.PostAsJsonAsync(Path, body, Cancel))));
        var id = Assert.Single(drafts.Select(draft => (long)draft["request"]!["id"]!).Distinct());
        var edit = new { documentReference = "P-2", notes = "Pasillo 1", version = (string?)drafts[0]["version"] };
        Assert.Equal("P-2", (string?)(await ApiAssert.OkAsync(_requester.PutAsJsonAsync($"{Path}/{id}", edit, Cancel)))["request"]!["documentReference"]);
        await ProblemAsync(_requester.PutAsJsonAsync($"{Path}/{id}", edit, Cancel), HttpStatusCode.Conflict, "adjustment_changed");

        var product = await AddProductAsync();
        await LineAsync(id, product, new { countedQuantity = "1" });
        await LineAsync(id, product, new { countedQuantity = "2" });
        Assert.Equal("2", (string?)Assert.Single((await ApiAssert.OkAsync(_requester.GetAsync($"{Path}/{id}", Cancel)))["lines"]!.AsArray())!["correctedQuantity"]);
        Assert.Empty((await ApiAssert.OkAsync(_requester.DeleteAsync($"{Path}/{id}/lines/{product}", Cancel)))["lines"]!.AsArray());
    }

    [Fact]
    public async Task Agregar_una_linea_mientras_se_presenta_no_deja_lineas_sin_revisar()
    {
        var (product, late) = (await AddLoadedAsync("5"), await AddLoadedAsync("5"));
        var id = await DraftAsync("diferencia_conteo");
        await LineAsync(id, product, new { countedQuantity = "4" });
        var adding = PutLineAsync(id, late, new { countedQuantity = "4" });
        await Task.WhenAll(adding, _requester.PostAsync($"{Path}/{id}/submit", null, Cancel));
        var detail = await ApiAssert.OkAsync(_requester.GetAsync($"{Path}/{id}", Cancel));
        Assert.Equal("pendiente", (string?)detail["request"]!["status"]);
        Assert.Equal((await adding).IsSuccessStatusCode ? 2 : 1, detail["lines"]!.AsArray().Count);
        await ProblemAsync(PutLineAsync(id, late, new { countedQuantity = "1" }), HttpStatusCode.Conflict, "adjustment_not_draft");
    }

    // Trazabilidad e integridad en la base

    [Fact]
    public async Task Desde_un_movimiento_se_llega_a_la_solicitud_y_sus_responsables()
    {
        var (requester, _, requesterId, _) = await api.CreateUserAsync(AccessPermissions.AdjustInventory);
        var (authorizer, _, authorizerId, _) = await api.CreateUserAsync(AccessPermissions.AuthorizeInventory);
        var product = await AddLoadedAsync("5");
        var id = await PendingAsync("merma", requester, (product, new { lostQuantity = "1" }));
        await ApiAssert.OkAsync(DecideAsync(id, "authorize", client: authorizer));
        var movement = (await MovementsAsync(product))[0]!;
        Assert.Equal((id, "merma"), ((long)movement["stockAdjustmentId"]!, (string?)movement["reason"]));
        Assert.NotNull((string?)movement["requestedBy"]);
        var movementId = (long)movement["id"]!;
        var trace = await api.WithDbAsync(db => db.StockMovements.Where(row => row.Id == movementId)
            .Select(row => new { row.UserId, row.StockAdjustmentLine!.StockAdjustment!.RequestedByUserId, row.StockAdjustmentLine.StockAdjustment.DecidedByUserId }).SingleAsync(Cancel));
        Assert.Equal((authorizerId, requesterId, (int?)authorizerId), (trace.UserId, trace.RequestedByUserId, trace.DecidedByUserId));
    }

    [Fact]
    public async Task Un_movimiento_con_referencias_no_se_elimina_actue_la_clave_foranea_o_el_disparador()
    {
        var product = await AddLoadedAsync("0");
        await ReceiveAsync(product, "50");
        var original = await LastMovementAsync(product);
        await AuthorizeAsync(await PendingAsync("error_registro", (product, new { correctQuantity = "5", correctedMovementId = original })));
        Assert.NotEqual(0, await ReferencesAsync(original));

        // Cuál de las dos barreras responde primero depende de SQL Server: importa que el movimiento siga igual.
        var error = await DeleteLeavesIntactAsync(original, product);
        Assert.True(error is ForeignKeyViolation or ImmutableMovement, $"Error inesperado: {error}");
    }

    [Fact]
    public async Task El_disparador_impide_eliminar_un_movimiento_sin_referencias()
    {
        var product = await AddLoadedAsync("5");
        await AuthorizeAsync(await PendingAsync("merma", (product, new { lostQuantity = "1" })));
        var movement = await LastMovementAsync(product);
        Assert.Equal(0, await ReferencesAsync(movement));

        Assert.Equal(ImmutableMovement, await DeleteLeavesIntactAsync(movement, product));
    }

    [Fact]
    public async Task La_base_impide_saltarse_el_flujo_con_sql_directo()
    {
        var product = await AddLoadedAsync("5");
        var unknown = await AddProductAsync();
        var pending = await PendingAsync("merma", (product, new { lostQuantity = "1" }));
        var executed = await PendingAsync("merma", (product, new { lostQuantity = "1" }));
        await AuthorizeAsync(executed);

        await RejectedByDatabaseAsync("no se modifican", $"UPDATE [StockMovement] SET [UserId] = [UserId] WHERE [ProductId] = {product}");
        await RejectedByDatabaseAsync("no se modifican", $"DELETE [StockMovement] WHERE [ProductId] = {product} AND [Type] = 'ajuste'");
        await RejectedByDatabaseAsync("no corresponde a una solicitud autorizada", $"INSERT [StockMovement]([ProductId],[Type],[Quantity],[BalanceAfter],[StockAdjustmentLineId],[UserId],[OccurredAt]) SELECT {product},'ajuste',-1,4,[Id],1,SYSUTCDATETIME() FROM [StockAdjustmentLine] WHERE [StockAdjustmentId] = {pending}");
        await RejectedByDatabaseAsync("UX_StockMovement_AdjustmentLine", $"INSERT [StockMovement]([ProductId],[Type],[Quantity],[BalanceAfter],[StockAdjustmentLineId],[UserId],[OccurredAt]) SELECT {product},'ajuste',-1,4,[Id],1,SYSUTCDATETIME() FROM [StockAdjustmentLine] WHERE [StockAdjustmentId] = {executed}", "IX_StockMovement_StockAdjustmentLineId_ProductId");
        await RejectedByDatabaseAsync("Sin dato", $"""
            INSERT [StockBalance]([ProductId],[Quantity],[UpdatedAt]) VALUES({unknown},5,SYSUTCDATETIME());
            INSERT [GoodsReceipt]([UserId],[ReceivedAt],[ClientRequestId]) VALUES(1,SYSUTCDATETIME(),NEWID());
            INSERT [GoodsReceiptLine]([GoodsReceiptId],[ProductId],[Quantity]) VALUES(SCOPE_IDENTITY(),{unknown},5);
            INSERT [StockMovement]([ProductId],[Type],[Quantity],[BalanceAfter],[GoodsReceiptLineId],[UserId],[OccurredAt]) VALUES({unknown},'recepcion',5,5,SCOPE_IDENTITY(),1,SYSUTCDATETIME());
            """);
        Assert.Null(await StockAsync(unknown));

        await RejectedByDatabaseAsync("Toda solicitud empieza como borrador", $"INSERT [StockAdjustment]([Reason],[Status],[RequestedByUserId],[CreatedAt],[RequestedAt],[ClientRequestId]) VALUES('diferencia_conteo','pendiente',1,SYSUTCDATETIME(),SYSUTCDATETIME(),NEWID())");
        await RejectedByDatabaseAsync("Cambio no permitido", $"UPDATE [StockAdjustment] SET [Notes] = 'otra' WHERE [Id] = {pending}");
        await RejectedByDatabaseAsync("Cambio no permitido", $"UPDATE [StockAdjustment] SET [Status] = 'borrador', [RequestedAt] = NULL WHERE [Id] = {pending}");
        await RejectedByDatabaseAsync("Cambio no permitido", $"UPDATE [StockAdjustment] SET [DecisionNote] = 'x' WHERE [Id] = {executed}");
        await RejectedByDatabaseAsync("sus líneas no cambian", $"UPDATE [StockAdjustmentLine] SET [CorrectedQuantity] = 1 WHERE [StockAdjustmentId] = {pending}");
        await RejectedByDatabaseAsync("no corresponden al motivo", $"UPDATE [StockAdjustment] SET [Status] = 'pendiente', [RequestedAt] = SYSUTCDATETIME() WHERE [Id] = {await DraftAsync("diferencia_conteo")}");
        await AssertReconciledAsync();
    }

    [Fact]
    public async Task La_unidad_no_cambia_mientras_el_producto_figure_en_una_solicitud_abierta()
    {
        var product = await AddProductAsync();
        var draft = await DraftAsync("carga_inicial");
        await LineAsync(draft, product, new { countedQuantity = "3" });
        await ProblemAsync(ChangeUnitAsync(product), HttpStatusCode.Conflict, "product_unit_locked");
        await SubmitAsync(draft);
        await ProblemAsync(ChangeUnitAsync(product), HttpStatusCode.Conflict, "product_unit_locked");
        await ApiAssert.OkAsync(DecideAsync(draft, "reject", "x"));
        await ApiAssert.OkAsync(ChangeUnitAsync(product));

        var discarded = await DraftAsync("carga_inicial");
        await LineAsync(discarded, product, new { countedQuantity = "3" });
        await ApiAssert.OkAsync(_requester.PostAsync($"{Path}/{discarded}/discard", null, Cancel));
        await ApiAssert.OkAsync(ChangeUnitAsync(product));

        // Si el cambio ocurrió a la vez que la anotación, se detecta al presentar.
        var stale = await DraftAsync("carga_inicial");
        await LineAsync(stale, product, new { countedQuantity = "3" });
        var unit = await CatalogData.AddUnitAsync(api);
        await api.WithDbAsync(db => db.Products.Where(row => row.Id == product).ExecuteUpdateAsync(set => set.SetProperty(row => row.UnitCode, unit), Cancel));
        await ProblemAsync(_requester.PostAsync($"{Path}/{stale}/submit", null, Cancel), HttpStatusCode.UnprocessableEntity, "unit_changed");
    }

    [Fact]
    public async Task La_unidad_sigue_admitiendo_decimales_mientras_una_solicitud_abierta_los_use()
    {
        var product = await AddProductAsync(allowsFractions: true);
        var unit = await api.WithDbAsync(db => db.Products.Where(row => row.Id == product).Select(row => row.UnitCode).SingleAsync(Cancel));
        var id = await DraftAsync("carga_inicial");
        await LineAsync(id, product, new { countedQuantity = "1.5" });
        Task<HttpResponseMessage> Change() => _requester.PutAsJsonAsync($"/api/v1/units/{unit}", new { name = "Unidad", symbol = "und", allowsFractions = false }, Cancel);
        await ProblemAsync(Change(), HttpStatusCode.Conflict, "unit_has_fractions");
        await ApiAssert.OkAsync(_requester.PostAsync($"{Path}/{id}/discard", null, Cancel));
        await ApiAssert.OkAsync(Change());
    }

    [Fact]
    public async Task La_verificacion_encuentra_un_saldo_que_no_coincide()
    {
        var product = await AddLoadedAsync("5");
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MarketDunasDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(Cancel);
        await db.StockBalances.Where(balance => balance.ProductId == product).ExecuteUpdateAsync(set => set.SetProperty(balance => balance.Quantity, 6m), Cancel);
        var orphan = await AddProductAsync();
        db.StockBalances.Add(new StockBalance { ProductId = orphan, Quantity = 1, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(Cancel);
        var result = await scope.ServiceProvider.GetRequiredService<StockAdjustmentService>().ReconcileAsync(Cancel);
        Assert.Contains(result.Mismatches, row => row.ProductId == product && row is { Balance: "6", MovementsTotal: "5" });
        Assert.Contains(result.Mismatches, row => row.ProductId == orphan && row.MovementsTotal is null);
    }

    [Fact]
    public async Task Todo_persiste_al_reiniciar_la_api()
    {
        var product = await AddLoadedAsync("20");
        var executed = await PendingAsync("merma", (product, new { lostQuantity = "4" }));
        await AuthorizeAsync(executed);
        var pending = await PendingAsync("diferencia_conteo", (product, new { countedQuantity = "15" }));
        var before = (await MovementsAsync(product)).ToJsonString();

        // Otro servidor, con la memoria vacía, sobre la misma base.
        await using var restarted = api.WithWebHostBuilder(_ => { });
        async Task<HttpClient> SignInAsync(HttpClient source, string name)
        {
            var client = restarted.CreateClient();
            client.DefaultRequestHeaders.Add("X-MarketDunas", "1");
            await ApiAssert.OkAsync(client.PostAsJsonAsync("/api/v1/auth/login", new { userName = name, password = api.Password }, Cancel));
            return client;
        }

        var admin = await SignInAsync(_requester, TestApi.AdminName);
        Assert.Equal(before, (await ApiAssert.OkAsync(admin.GetAsync($"/api/v1/stock-movements?productId={product}", Cancel)))["items"]!.ToJsonString());
        Assert.Equal("ejecutada", (string?)(await ApiAssert.OkAsync(admin.GetAsync($"{Path}/{executed}", Cancel)))["request"]!["status"]);
        var (_, name, _, _) = await api.CreateUserAsync(AccessPermissions.AuthorizeInventory);
        await ApiAssert.OkAsync(DecideAsync(pending, "authorize", client: await SignInAsync(_authorizer, name)));
        Assert.Equal("15", await StockAsync(product));
    }

    [Fact]
    public async Task La_migracion_se_revierte_y_se_reaplica_pero_no_sobre_existencias_sin_carga_inicial()
    {
        // Base propia y desechable: no afecta a la que comparten las demás pruebas.
        var source = await api.WithDbAsync(db => Task.FromResult(db.Database.GetConnectionString()!));
        var connection = new SqlConnectionStringBuilder(source) { InitialCatalog = $"MarketDunas_Test_{Guid.NewGuid():N}" }.ConnectionString;
        await using var db = new MarketDunasDbContext(new DbContextOptionsBuilder<MarketDunasDbContext>().UseSqlServer(connection).Options);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(cancellationToken: Cancel);
            await migrator.MigrateAsync("PurchaseSuggestions", Cancel);
            Assert.Equal(0, await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.objects WHERE [name] LIKE 'StockAdj%' OR [name] LIKE 'TR[_]Stock%'").SingleAsync(Cancel));
            await db.Database.ExecuteSqlAsync($"INSERT [Product]([Code],[Name],[UnitCode],[IsActive]) SELECT TOP 1 'X','X',[Code],1 FROM [UnitOfMeasure]; INSERT [StockBalance]([ProductId],[Quantity],[UpdatedAt]) SELECT [Id],1,SYSUTCDATETIME() FROM [Product]", Cancel);
            Assert.Equal(51000, (await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(cancellationToken: Cancel))).Number);
            await db.Database.ExecuteSqlAsync($"DELETE [StockBalance]", Cancel);
            await migrator.MigrateAsync(cancellationToken: Cancel);
            Assert.Empty(await db.Database.GetPendingMigrationsAsync(Cancel));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    // Ayudas

    private Task<int> AddProductAsync(bool allowsFractions = false) => CatalogData.AddProductAsync(api, allowsFractions);

    private async Task<int> AddLoadedAsync(string quantity, bool allowsFractions = false)
    {
        var id = await AddProductAsync(allowsFractions);
        await CatalogData.LoadStockAsync(api, _requester, quantity, id);
        return id;
    }

    private Task<HttpResponseMessage> CreateAsync(string reason, string? document = null, string? notes = null, HttpClient? client = null) =>
        (client ?? _requester).PostAsJsonAsync(Path, new { clientRequestId = Guid.NewGuid(), reason, documentReference = document, notes }, Cancel);

    private async Task<long> DraftAsync(string reason, HttpClient? client = null) =>
        (long)(await ApiAssert.OkAsync(CreateAsync(reason, "PLANILLA-1", "Hallado en el anaquel", client)))["request"]!["id"]!;

    private Task<HttpResponseMessage> PutLineAsync(long id, int productId, object body, HttpClient? client = null) =>
        (client ?? _requester).PutAsJsonAsync($"{Path}/{id}/lines/{productId}", body, Cancel);

    private Task<JsonNode> LineAsync(long id, int productId, object body, HttpClient? client = null) => ApiAssert.OkAsync(PutLineAsync(id, productId, body, client));

    private Task<JsonNode> SubmitAsync(long id, HttpClient? client = null) => ApiAssert.OkAsync((client ?? _requester).PostAsync($"{Path}/{id}/submit", null, Cancel));

    private Task<long> PendingAsync(string reason, params (int ProductId, object Body)[] lines) => PendingAsync(reason, _requester, lines);

    private async Task<long> PendingAsync(string reason, HttpClient client, params (int ProductId, object Body)[] lines)
    {
        var id = await DraftAsync(reason, client);
        foreach (var (productId, body) in lines)
        {
            await LineAsync(id, productId, body, client);
        }

        await SubmitAsync(id, client);
        return id;
    }

    private Task<HttpResponseMessage> DecideAsync(long id, string action, string? note = null, HttpClient? client = null) =>
        (client ?? _authorizer).PostAsJsonAsync($"{Path}/{id}/{action}", new { note }, Cancel);

    private Task<JsonNode> AuthorizeAsync(long id) => ApiAssert.OkAsync(DecideAsync(id, "authorize"));

    private Task<JsonNode> ReceiveAsync(int productId, string quantity) =>
        ApiAssert.OkAsync(_requester.PostAsJsonAsync("/api/v1/goods-receipts", new { clientRequestId = Guid.NewGuid(), lines = new[] { new { productId, quantity } } }, Cancel));

    private async Task<JsonArray> MovementsAsync(int productId) => (await ApiAssert.OkAsync(_requester.GetAsync($"/api/v1/stock-movements?productId={productId}", Cancel)))["items"]!.AsArray();

    private async Task<long> LastMovementAsync(int productId) => (long)(await MovementsAsync(productId))[0]!["id"]!;

    private async Task<IEnumerable<JsonNode?>> DifferencesAsync(string reason, int productId) =>
        (await ApiAssert.OkAsync(_requester.GetAsync($"/api/v1/stock-differences?reason={reason}&pageSize=200", Cancel)))["items"]!.AsArray().Where(row => (int)row!["productId"]! == productId);

    private Task<string?> StockAsync(int productId) => api.WithDbAsync(async db =>
        await db.StockBalances.Where(balance => balance.ProductId == productId).Select(balance => (decimal?)balance.Quantity).SingleOrDefaultAsync(Cancel) is { } quantity ? Quantity.Format(quantity) : null);

    private Task<(decimal, DateTime)> BalanceRowAsync(int productId) => api.WithDbAsync(async db =>
    {
        var row = await db.StockBalances.AsNoTracking().SingleAsync(balance => balance.ProductId == productId, Cancel);
        return (row.Quantity, row.UpdatedAt);
    });

    private Task<string> StatusAsync(long id) => api.WithDbAsync(db => db.StockAdjustments.Where(adjustment => adjustment.Id == id).Select(adjustment => adjustment.Status).SingleAsync(Cancel));

    private async Task<HttpResponseMessage> ChangeUnitAsync(int productId)
    {
        var product = await ApiAssert.OkAsync(_requester.GetAsync($"/api/v1/products/{productId}", Cancel));
        return await _requester.PutAsJsonAsync($"/api/v1/products/{productId}", new { code = (string)product["code"]!, name = "Demo", unitCode = await CatalogData.AddUnitAsync(api), version = (string)product["version"]! }, Cancel);
    }

    private static JsonNode Line(JsonNode detail, int productId) => detail["lines"]!.AsArray().Single(line => (int)line!["productId"]! == productId)!;

    private static Task<JsonNode> ProblemAsync(Task<HttpResponseMessage> request, HttpStatusCode status, string code) => ApiAssert.ProblemAsync(request, status, code);

    private async Task AssertReconciledAsync()
    {
        var result = await ApiAssert.OkAsync(_authorizer.GetAsync("/api/v1/stock-reconciliation", Cancel));
        Assert.True((int)result["products"]! > 0);
        Assert.Empty(result["mismatches"]!.AsArray());
    }

    private const int ForeignKeyViolation = 547;
    private const int ImmutableMovement = 51001;

    /// <summary>Filas que apuntan al movimiento: con alguna, la clave foránea puede actuar antes que el disparador.</summary>
    private Task<int> ReferencesAsync(long movementId) => api.WithDbAsync(async db =>
        await db.StockMovements.CountAsync(row => row.CorrectsMovementId == movementId, Cancel)
        + await db.StockAdjustmentLines.CountAsync(row => row.CorrectedMovementId == movementId || row.LastMovementId == movementId, Cancel));

    /// <summary>Intenta borrar el movimiento por SQL, comprueba que nada cambió y devuelve el número de error.</summary>
    private async Task<int> DeleteLeavesIntactAsync(long movementId, int productId)
    {
        // Todas las columnas de todos los movimientos del producto, y su existencia.
        Task<string> SnapshotAsync() => api.WithDbAsync(db => db.Database.SqlQuery<string>(
            $"SELECT CONCAT((SELECT * FROM [StockMovement] WHERE [ProductId] = {productId} ORDER BY [Id] FOR JSON PATH, INCLUDE_NULL_VALUES), (SELECT * FROM [StockBalance] WHERE [ProductId] = {productId} FOR JSON PATH)) AS [Value]").SingleAsync(Cancel));
        var before = await SnapshotAsync();
        Assert.Contains($"\"Id\":{movementId},", before, StringComparison.Ordinal);
        // Sin transacción propia: si la base lo permitiera, el borrado quedaría hecho y la comparación lo mostraría.
        var exception = await Assert.ThrowsAsync<SqlException>(() => api.WithDbAsync(db => db.Database.ExecuteSqlAsync($"DELETE [StockMovement] WHERE [Id] = {movementId}", Cancel)));
        Assert.Equal(before, await SnapshotAsync());
        await AssertReconciledAsync();
        return exception.Number;
    }

    private async Task RejectedByDatabaseAsync(string expected, FormattableString sql, string? alternative = null)
    {
        // En una transacción: un disparador deshace solo su instrucción si no la hubiera.
        var exception = await Assert.ThrowsAsync<SqlException>(() => api.WithDbAsync(async db =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(Cancel);
            await db.Database.ExecuteSqlAsync(sql, Cancel);
            await transaction.CommitAsync(Cancel);
        }));
        Assert.True(exception.Message.Contains(expected, StringComparison.Ordinal) || (alternative is not null && exception.Message.Contains(alternative, StringComparison.Ordinal)), exception.Message);
    }
}
