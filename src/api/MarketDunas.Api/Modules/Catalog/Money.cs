using System.Globalization;
using System.Text.RegularExpressions;

namespace MarketDunas.Api.Modules.Catalog;

/// <summary>Importes DECIMAL(18,2) como texto exacto. Con más de dos decimales se rechaza: no se redondea (D8 pendiente).</summary>
public static partial class Money
{
    [GeneratedRegex(@"^[0-9]{1,16}(\.[0-9]{1,2})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static bool TryParse(string text, out decimal value)
    {
        value = 0;
        return Pattern().IsMatch(text) && decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    public static string? Format(decimal? value) => value?.ToString("0.00", CultureInfo.InvariantCulture);
}
