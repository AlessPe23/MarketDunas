using System.Globalization;
using System.Text.RegularExpressions;

namespace MarketDunas.Api.Modules.Inventory;

/// <summary>Cantidades DECIMAL(18,3) como texto exacto. Con más de tres decimales se rechaza: no se redondea.</summary>
public static partial class Quantity
{
    // Nueve enteros por operación: deja margen para que el saldo acumulado nunca desborde la columna.
    [GeneratedRegex(@"^[0-9]{1,9}(\.[0-9]{1,3})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    /// <summary>
    /// Lee una cantidad compatible con la unidad. Devuelve el motivo del rechazo, o nulo si es válida.
    /// Debe ser mayor que cero, salvo en conteos y correcciones (<paramref name="allowZero"/>).
    /// </summary>
    public static string? Read(string? text, bool allowsFractions, out decimal value, bool allowZero = false)
    {
        value = 0;
        if (text is null || !Pattern().IsMatch(text) || !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value))
        {
            return "Debe ser un texto decimal con hasta 3 decimales, por ejemplo \"2.500\".";
        }

        if (value == 0 && !allowZero)
        {
            return "Debe ser mayor que cero.";
        }

        return !allowsFractions && value % 1 != 0 ? "La unidad del producto no admite decimales." : null;
    }

    /// <summary>Sin ceros finales: "12", "2.5".</summary>
    public static string Format(decimal value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
