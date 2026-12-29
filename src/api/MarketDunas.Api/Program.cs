using System.Text.Json.Serialization;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Infrastructure.Security;
using MarketDunas.Api.Modules.Catalog;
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

builder.Services.AddCatalogModule();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<LocalDevelopmentOnly>();

app.MapGroup("/api/v1").MapCatalogEndpoints();

app.Run();
