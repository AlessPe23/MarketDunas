namespace MarketDunas.Api.Modules.Catalog;

/// <summary>Datos de un producto ya validados y normalizados.</summary>
public sealed record ProductInput(
    string Code,
    string Name,
    string? Brand,
    int? CategoryId,
    string UnitCode,
    int? SupplierId,
    decimal? PurchasePrice,
    decimal? SalePrice)
{
    /// <summary>Valida el formato. Devuelve los errores por campo; si no hay ninguno, <paramref name="input"/> tiene valor.</summary>
    public static Dictionary<string, string> Validate(ProductRequest request, out ProductInput? input)
    {
        var errors = new Dictionary<string, string>();
        var code = Required("code", request.Code, CatalogLimits.ProductCode);
        var name = Required("name", request.Name, CatalogLimits.ProductName);
        var unitCode = Required("unitCode", request.UnitCode, CatalogLimits.UnitCode);
        var brand = string.IsNullOrWhiteSpace(request.Brand) ? null : request.Brand.Trim();
        if (brand?.Length > CatalogLimits.Brand)
        {
            errors["brand"] = $"No puede superar {CatalogLimits.Brand} caracteres.";
        }

        var purchasePrice = Price("purchasePrice", request.PurchasePrice);
        var salePrice = Price("salePrice", request.SalePrice);

        input = errors.Count > 0
            ? null
            : new ProductInput(code, name, brand, request.CategoryId, unitCode, request.SupplierId, purchasePrice, salePrice);
        return errors;

        string Required(string field, string? value, int maxLength)
        {
            var text = value?.Trim() ?? "";
            if (text.Length == 0)
            {
                errors[field] = "Es obligatorio.";
            }
            else if (text.Length > maxLength)
            {
                errors[field] = $"No puede superar {maxLength} caracteres.";
            }

            return text;
        }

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
        product.CategoryId = CategoryId;
        product.UnitCode = UnitCode;
        product.SupplierId = SupplierId;
        product.PurchasePrice = PurchasePrice;
        product.SalePrice = SalePrice;
    }
}
