using System.Text.RegularExpressions;
using MarketDunas.Api.Infrastructure.Errors;

namespace MarketDunas.Api.Modules.Catalog;

/// <summary>Clase de un código de barras. Se calcula siempre a partir del código; no se guarda ni cambia el código.</summary>
public enum BarcodeKind
{
    /// <summary>Longitud y dígito de control del estándar GS1.</summary>
    Gs1,

    /// <summary>Sin el formato de GS1, o con un prefijo que GS1 reserva para uso interno de cada negocio.</summary>
    Internal,

    /// <summary>Tiene la longitud de un GS1, pero su último dígito no coincide. Puede ser interno o estar mal escrito: se acepta y queda identificado.</summary>
    WrongCheckDigit,
}

/// <summary>Reglas técnicas de un código de barras. Es independiente del código interno (SKU) y nunca lo reemplaza.</summary>
public static partial class Barcode
{
    /// <summary>GS1-128 admite hasta 48 caracteres.</summary>
    public const int MaxLength = 48;
    public const int MaxPerProduct = 20;

    [GeneratedRegex(@"^[\x20-\x7E]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Printable();

    [GeneratedRegex(@"^[0-9](\.[0-9]+)?E\+[0-9]+\z", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Scientific();

    /// <summary>Explica por qué no se puede guardar, o devuelve nulo si es válido. Los espacios forman parte del código.</summary>
    public static string? Problem(string code) => code switch
    {
        _ when string.IsNullOrWhiteSpace(code) => "Está vacío.",
        { Length: > MaxLength } => $"Supera {MaxLength} caracteres.",
        _ when !Printable().IsMatch(code) => "Solo admite letras sin tilde, números y signos.",
        _ when Scientific().IsMatch(code.Trim()) => "Está en notación científica: la hoja de cálculo perdió sus dígitos.",
        _ => null,
    };

    public static BarcodeKind Classify(string code)
    {
        if (code.Length is not (8 or 12 or 13 or 14) || !code.All(char.IsAsciiDigit))
        {
            return BarcodeKind.Internal;
        }

        var sum = 0;
        for (var index = code.Length - 2; index >= 0; index--)
        {
            sum += (code[index] - '0') * ((code.Length - index) % 2 == 0 ? 3 : 1);
        }

        if ((10 - (sum % 10)) % 10 != code[^1] - '0')
        {
            return BarcodeKind.WrongCheckDigit;
        }

        return IsRestricted(code) ? BarcodeKind.Internal : BarcodeKind.Gs1;
    }

    /// <summary>Prefijos de circulación restringida de GS1: 02, 04 y 20 a 29; en códigos de 8 dígitos, los que empiezan con 0 o 2.</summary>
    private static bool IsRestricted(string code)
    {
        if (code.Length == 8)
        {
            return code[0] is '0' or '2';
        }

        var item = code.PadLeft(14, '0')[1..];
        return item[0] == '2' || (item[0] == '0' && item[1] is '2' or '4');
    }

    /// <summary>Valida la lista de un producto sin alterar ningún código. Nulo significa que no se envió.</summary>
    public static IReadOnlyList<string>? ReadList(IReadOnlyList<string?>? values, FieldErrors errors)
    {
        if (values is null)
        {
            return null;
        }

        var codes = values.Select(value => value ?? "").ToList();
        if (codes.Count > MaxPerProduct)
        {
            errors["barcodes"] = $"Un producto admite hasta {MaxPerProduct} códigos de barras.";
        }
        else if (codes.Select(code => (Code: code, Problem: Problem(code))).FirstOrDefault(item => item.Problem is not null) is { Problem: { } problem } invalid)
        {
            errors["barcodes"] = string.IsNullOrWhiteSpace(invalid.Code) || invalid.Code.Length > MaxLength ? $"Hay un código que no es válido. {problem}" : $"«{invalid.Code}» no es válido. {problem}";
        }
        // SQL Server no distingue los espacios finales al comparar: «A» y «A » serían el mismo código.
        else if (codes.Select(code => code.TrimEnd()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != codes.Count)
        {
            errors["barcodes"] = "Hay un código de barras repetido.";
        }

        return codes;
    }
}
