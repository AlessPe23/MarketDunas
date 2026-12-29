using MarketDunas.Api.Modules.Catalog;

namespace MarketDunas.Api.Tests;

public sealed class MoneyTests
{
    [Theory]
    [InlineData("0", "0.00")]
    [InlineData("12.5", "12.50")]
    [InlineData("9999999999999999.99", "9999999999999999.99")]
    public void Conserva_el_importe_exacto(string text, string expected)
    {
        Assert.True(Money.TryParse(text, out var value));
        Assert.Equal(expected, Money.Format(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("1.005")]
    [InlineData("1,50")]
    [InlineData("1e3")]
    [InlineData(" 1")]
    [InlineData("1\n")]
    [InlineData("١")]
    [InlineData("10000000000000000")]
    public void Rechaza_sin_redondear(string text) => Assert.False(Money.TryParse(text, out _));
}
