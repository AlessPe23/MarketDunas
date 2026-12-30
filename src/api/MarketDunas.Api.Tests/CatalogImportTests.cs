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
