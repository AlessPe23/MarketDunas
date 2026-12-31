using MarketDunas.Api.Infrastructure.Errors;

namespace MarketDunas.Api.Modules.Catalog;

/// <summary>Datos de un producto ya validados y normalizados.</summary>
public sealed record ProductInput(
    string Code,
    string Name,
    string? Brand,
    string? Presentation,
    int? CategoryId,
    string UnitCode,
    int? SupplierId,
    decimal? PurchasePrice,
    decimal? SalePrice,
    IReadOnlyList<string>? Barcodes)
{
    /// <summary>Valida el formato. Devuelve los errores por campo; si no hay ninguno, <paramref name="input"/> tiene valor.</summary>
    public static FieldErrors Validate(ProductRequest request, out ProductInput? input)
    {
        var errors = new FieldErrors();
        var code = errors.Required("code", request.Code, CatalogLimits.ProductCode);
        var name = errors.Required("name", request.Name, CatalogLimits.ProductName);
        var unitCode = errors.Required("unitCode", request.UnitCode, CatalogLimits.UnitCode);
        var brand = errors.Optional("brand", request.Brand, CatalogLimits.Brand);
        var presentation = errors.Optional("presentation", request.Presentation, CatalogLimits.Presentation);
        var purchasePrice = Price("purchasePrice", request.PurchasePrice);
        var salePrice = Price("salePrice", request.SalePrice);
        var barcodes = Barcode.ReadList(request.Barcodes, errors);

        input = errors.Count > 0
            ? null
            : new ProductInput(code, name, brand, presentation, request.CategoryId, unitCode, request.SupplierId, purchasePrice, salePrice, barcodes);
        return errors;

        decimal? Price(string field, string? value)
        {
            if (value is null)
            {
                return null;
            }

            if (Money.TryParse(value, out var amount))
            {
                return amount;
            }

            errors[field] = "Debe ser un texto decimal no negativo con hasta 2 decimales, por ejemplo \"12.50\".";
            return null;
        }
    }

    public static bool TryParseVersion(string? text, out byte[] version)
    {
        version = new byte[8];
        return text is not null && Convert.TryFromBase64String(text, version, out var length) && length == version.Length;
    }

    public void ApplyTo(Product product)
    {
        product.Code = Code;
        product.Name = Name;
        product.Brand = Brand;
        product.Presentation = Presentation;
        product.CategoryId = CategoryId;
        product.UnitCode = UnitCode;
        product.SupplierId = SupplierId;
        product.PurchasePrice = PurchasePrice;
        product.SalePrice = SalePrice;
    }
}
