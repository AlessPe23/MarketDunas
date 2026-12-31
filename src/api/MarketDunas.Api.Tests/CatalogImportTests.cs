using System.IO.Compression;
using System.Net;
using System.Security;
using System.Text;
using System.Text.Json.Nodes;
using MarketDunas.Api.Modules.CatalogImport;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Tests;

/// <summary>Usa libros generados aquí con productos ficticios: el archivo real nunca entra al repositorio.</summary>
public sealed class CatalogImportTests(TestApi api)
{
    private static readonly string[] Header = ["Tipo de Producto", "Producto", "Variante", "SKU", "Stock", "Último costo", "Precio Venta Bruto"];
    private readonly HttpClient _client = api.CreateAdminClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void Clasifica_filas_validas_rechazadas_y_con_avisos()
    {
        var plan = Plan(
            ["SNACKS", "MARCA A", "PAPAS 100 GR", "A1", "3", "9.99", "2.5"],
            ["SNACK", "MARCA A", "CAMOTE 50 GR", "A2", "3", "1", "1"],
            ["SNACKS", "MARCA A", "MANI  50 GR", "a1", "3", "1", "1"],
            ["GRANOS", "A GRANEL", "ARROZ X KG", "A3", "2.5", "1", "4.2"],
            ["GRANOS", "BOLSA", "ARROZ X 5 KG", "A4", "2", "1", "0"],
            ["", "OTRO", "COSA RARA", "A5", "1.5", "1", "3"],
            ["GRANOS", "MARCA B", "SIN CODIGO", "", "1", "1", "1"]);

        Assert.Equal(["A1", "A2", "A3", "A4", "A5"], plan.Products.Select(product => product.Code));
        Assert.Equal(["und", "und", "kg", "und", "und"], plan.Products.Select(product => product.UnitCode));
        Assert.Equal("MARCA A PAPAS 100 GR", plan.Products[0].Name);
        Assert.Equal("Snacks", plan.Products[1].Category);
        Assert.Null(plan.Products[3].SalePrice);
        Assert.Null(plan.Products[4].Category);
        Assert.Equal(["SKU repetido: ya figura en la fila 5.", "No tiene SKU."], plan.Rejected.Select(issue => issue.Message));
        Assert.Equal([new MergedCategory("SNACK", "Snacks")], plan.MergedCategories);
        Assert.Equal(3, plan.Warnings.Count);
    }

    [Fact]
    public async Task Analizar_no_guarda_nada_y_confirmar_registra_sin_existencias_ni_costos()
    {
        var code = CatalogData.NewCode();
        var file = Workbook([Header, ["CAT " + code, "MARCA", "PRODUCTO & CIA", code, "8", "7.77", "12.5"]]);
        var preview = await ApiAssert.OkAsync(PostAsync("/preview", file));
        Assert.Equal(1, (int)preview["toCreate"]!);
        Assert.Null(preview["imported"]);
        Assert.False(await api.WithDbAsync(db => db.Products.AnyAsync(product => product.Code == code)));

        await ApiAssert.ProblemAsync(PostAsync("?fileHash=otro", file), HttpStatusCode.Conflict, "file_changed");
        var result = await ApiAssert.OkAsync(PostAsync($"?fileHash={preview["fileHash"]}", file));
        Assert.Equal(1, (int)result["imported"]!);

        var product = await api.WithDbAsync(db => db.Products.Include(candidate => candidate.Category).SingleAsync(candidate => candidate.Code == code));
        Assert.Equal("MARCA PRODUCTO & CIA", product.Name);
        Assert.Equal(12.5m, product.SalePrice);
        Assert.Null(product.PurchasePrice);
        Assert.False(await api.WithDbAsync(db => db.StockBalances.AnyAsync(balance => balance.ProductId == product.Id)));
        Assert.DoesNotContain("7.77", result.ToJsonString(), StringComparison.Ordinal);

        var again = await ApiAssert.OkAsync(PostAsync($"?fileHash={preview["fileHash"]}", file));
        Assert.Equal(0, (int)again["imported"]!);
        Assert.Equal(1, (int)again["alreadyRegistered"]!);
    }

    [Fact]
    public void Lee_el_codigo_de_barras_sin_deducirlo_del_sku_y_aparta_los_dudosos()
    {
        string[] header = ["SKU", "Producto", "Variante", "Código de Barras"];
        var plan = CatalogImportPlan.Build(XlsxReader.Read(new MemoryStream(Workbook([
            header, ["B1", "P", "UNO", "7750000000011"], ["B2", "P", "DOS", ""], ["B3", "P", "TRES", "7.75E+12"],
            ["B4", "P", "CUATRO", "111"], ["B5", "P", "CINCO", "111"], ["B6", "P", "SEIS", "B6"], ["B7", "P", "SIETE", "12 A"]]))));
        Assert.Equal(["7750000000011", null, null, null, null, "B6", "12 A"], plan.Products.Select(product => product.Barcode));
        Assert.Equal([4, 5, 6, 8], plan.Warnings.Where(issue => issue.Message.Contains("código de barras", StringComparison.Ordinal)).Select(issue => issue.Row));
        Assert.All(Plan(["", "P", "SIN COLUMNA", "C1", "1", "1", "1"]).Products, product => Assert.Null(product.Barcode));
    }

    [Fact]
    public async Task Conserva_los_espacios_del_codigo_de_barras_y_solo_de_el()
    {
        string[] header = [.. Header, "Código de barras"];
        var codes = Enumerable.Range(0, 5).Select(_ => CatalogData.NewCode()).ToArray();
        var mark = $"{Random.Shared.NextInt64(1_000_000_000, 9_999_999_999)}";
        string[] bars = [$" {mark}1", $"{mark}2 ", $"{mark}3  A 1", $"{mark}4", $" {mark}4 "];
        var file = Workbook([header, .. codes.Select((code, index) => new[] { "Cat", " MARCA ", $"ITEM  {index} ", $" {code} ", "1", "1", "5", bars[index] })]);
        var preview = await ApiAssert.OkAsync(PostAsync("/preview", file));
        await ApiAssert.OkAsync(PostAsync($"?fileHash={preview["fileHash"]}", file));

        var saved = await api.WithDbAsync(db => db.Products.Include(product => product.Barcodes).Where(product => codes.Contains(product.Code)).ToListAsync(Cancel));
        // Los dos últimos solo difieren en espacios: no se sabe de cuál es, así que no se asigna a ninguno.
        Assert.Equal([bars[0], bars[1], bars[2], null, null], codes.Select(code => saved.Single(product => product.Code == code).Barcodes.SingleOrDefault()?.Code));
        Assert.Equal("MARCA ITEM 0", saved.Single(product => product.Code == codes[0]).Name);

        var again = await ApiAssert.OkAsync(PostAsync("/preview", file));
        Assert.Equal(0, (int)again["barcodes"]!["forRegistered"]!);
    }

    [Fact]
    public async Task Volver_a_importar_solo_completa_los_codigos_de_barras_que_faltan()
    {
        string[] header = [.. Header, "Código de barras"];
        var codes = Enumerable.Range(0, 4).Select(_ => CatalogData.NewCode()).ToArray();
        var bars = Enumerable.Range(0, 4).Select(_ => $"8{Random.Shared.NextInt64(1_000_000_000_000_000, 9_999_999_999_999_999)}").ToArray();
        byte[] File(Func<int, string> bar, string price) =>
            Workbook([header, .. codes.Select((code, index) => new[] { "Cat", "MARCA", $"ITEM {index}", code, "1", "1", price, bar(index) })]);

        // Primera carga, sin códigos de barras: así quedó el catálogo antes de este cambio.
        await ImportAsync(File(_ => "", "5"), "a.xlsx");
        await api.WithDbAsync(async db =>
        {
            var second = await db.Products.Include(product => product.Barcodes).SingleAsync(product => product.Code == codes[1]);
            second.Barcodes.Add(new() { Code = $"{bars[1]}0" });
            // El código que el archivo da al tercero ya es del cuarto.
            var fourth = await db.Products.Include(product => product.Barcodes).SingleAsync(product => product.Code == codes[3]);
            fourth.Barcodes.Add(new() { Code = bars[2] });
            await db.SaveChangesAsync(Cancel);
        });
        var before = await SnapshotAsync();

        var result = await ImportAsync(File(index => bars[index], "9.99"), "C:\\carpeta\\stock.xlsx");
        Assert.Equal(0, (int)result["imported"]!);
        Assert.Equal((4, 0, 1), ((int)result["barcodes"]!["inFile"]!, (int)result["barcodes"]!["forNew"]!, (int)result["barcodes"]!["forRegistered"]!));
        Assert.Equal(3, result["warnings"]!.AsArray().Count);
        var after = await SnapshotAsync();
        Assert.Equal(before.Select(item => (item.Code, item.Name, item.SalePrice)), after.Select(item => (item.Code, item.Name, item.SalePrice)));
        Assert.Equal([bars[0], $"{bars[1]}0", "", bars[2]], after.Select(item => item.Barcodes));

        // El historial dice quién importó qué archivo y enlaza el cambio del producto.
        var import = (await ApiAssert.OkAsync(_client.GetAsync("/api/v1/audit-log?type=importacion&pageSize=200", Cancel)))["items"]!.AsArray()
            .First(entry => (string?)entry!["changes"]![0]!["to"] == (string?)result["fileHash"])!;
        Assert.Equal("stock.xlsx", (string?)import["entityLabel"]);
        Assert.Equal("Administración de prueba", (string?)import["userName"]);
        var history = await ApiAssert.OkAsync(_client.GetAsync($"/api/v1/audit-log?type=producto&entityId={after[0].Id}", Cancel));
        Assert.Equal("stock.xlsx", (string?)history["items"]![0]!["importFile"]);
        Assert.Equal($"[{{\"field\":\"barcodes\",\"from\":null,\"to\":\"{bars[0]}\"}}]", history["items"]![0]!["changes"]!.ToJsonString());

        async Task<JsonNode> ImportAsync(byte[] file, string name)
        {
            var preview = await ApiAssert.OkAsync(PostAsync("/preview", file));
            return await ApiAssert.OkAsync(PostAsync($"?fileHash={preview["fileHash"]}&fileName={Uri.EscapeDataString(name)}", file));
        }

        Task<List<(int Id, string Code, string Name, decimal? SalePrice, string Barcodes)>> SnapshotAsync() => api.WithDbAsync(async db =>
        {
            var products = await db.Products.Include(product => product.Barcodes).Where(product => codes.Contains(product.Code)).ToListAsync(Cancel);
            return codes.Select(code => products.Single(product => product.Code == code))
                .Select(product => (product.Id, product.Code, product.Name, product.SalePrice, string.Join(",", product.Barcodes.Select(barcode => barcode.Code)))).ToList();
        });
    }

    [Fact]
    public async Task Rechaza_archivos_que_no_son_un_reporte_de_productos()
    {
        await ApiAssert.ProblemAsync(PostAsync("/preview", Encoding.UTF8.GetBytes("hola")), HttpStatusCode.UnprocessableEntity, "unreadable_file");
        await ApiAssert.ProblemAsync(PostAsync("/preview", Workbook([["Nombre", "Precio"]])), HttpStatusCode.UnprocessableEntity, "unreadable_file");
        await ApiAssert.ProblemAsync(PostAsync("/preview", Workbook([Header], "<!DOCTYPE x [<!ENTITY a \"b\">]>")), HttpStatusCode.UnprocessableEntity, "unreadable_file");
    }

    [Fact]
    public void Lee_textos_compartidos_y_con_formato()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "xl/sharedStrings.xml", "<sst><si><t>Uno</t></si><si><r><t>Dos </t></r><r><t>partes</t></r><rPh><t>no</t></rPh></si></sst>");
            Write(archive, "xl/worksheets/sheet1.xml", "<worksheet><sheetData><row r=\"3\"><c r=\"B3\" t=\"s\"><v>1</v></c><c r=\"AA3\"><f>1+1</f><v>2</v></c><c r=\"AB3\" t=\"s\"><v>0</v></c></row></sheetData></worksheet>");
        }

        stream.Position = 0;
        var row = Assert.Single(XlsxReader.Read(stream));
        Assert.Equal(3, row.Number);
        Assert.Equal(new Dictionary<string, string> { ["B"] = "Dos partes", ["AA"] = "2", ["AB"] = "Uno" }, row.Cells);
    }

    // Las filas del reporte real empiezan con «Sucursal» y «Filtros»; el encabezado queda en la fila 4.
    private static CatalogImportPlan Plan(params string[][] rows) =>
        CatalogImportPlan.Build(XlsxReader.Read(new MemoryStream(Workbook([["Sucursal", "X"], ["Filtros", "Y"], [], Header, .. rows]))));

    private static byte[] Workbook(string[][] rows, string prolog = "")
    {
        var xml = new StringBuilder(prolog).Append("<worksheet><sheetData>");
        for (var row = 0; row < rows.Length; row++)
        {
            xml.Append($"<row r=\"{row + 1}\">");
            for (var column = 0; column < rows[row].Length; column++)
            {
                xml.Append($"<c r=\"{(char)('A' + column)}{row + 1}\" t=\"inlineStr\"><is><t>{SecurityElement.Escape(rows[row][column])}</t></is></c>");
            }

            xml.Append("</row>");
        }

        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "xl/worksheets/sheet1.xml", xml.Append("</sheetData></worksheet>").ToString());
        }

        return stream.ToArray();
    }

    private static void Write(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());
        writer.Write(content);
    }

    private Task<HttpResponseMessage> PostAsync(string path, byte[] file) => _client.PostAsync($"/api/v1/catalog-imports{path}", new ByteArrayContent(file), Cancel);
}
