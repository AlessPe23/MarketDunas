using System.Text.Json.Serialization;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Infrastructure.Security;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Audit;
using MarketDunas.Api.Modules.Catalog;
using MarketDunas.Api.Modules.CatalogImport;
using MarketDunas.Api.Modules.Dashboard;
using MarketDunas.Api.Modules.Inventory;
using MarketDunas.Api.Modules.Suggestions;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

LocalDevelopmentOnly.EnsureAllowed(builder.Environment);

builder.Services.AddDbContext<MarketDunasDbContext>((services, options) =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("MarketDunas");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Falta la cadena de conexión «ConnectionStrings:MarketDunas». Configúrala con .NET User Secrets (ver src/api/README.md).");
    }

    options.UseSqlServer(connectionString);
});

builder.Services.AddApiProblems();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    // Los decimales viajan como texto y los enteros como número: no se aceptan conversiones silenciosas.
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddAccessModule();
builder.Services.AddCatalogModule();
builder.Services.AddCatalogImportModule();
builder.Services.AddInventoryModule();
builder.Services.AddSuggestionsModule();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<LocalDevelopmentOnly>();
app.UseMiddleware<RequestOriginGuard>();
app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api/v1");
api.MapAccessEndpoints();
api.MapCatalogEndpoints();
api.MapCatalogImportEndpoints();
api.MapInventoryEndpoints();
api.MapSuggestionEndpoints();
api.MapDashboardEndpoints();
api.MapAuditEndpoints();

app.Run();
