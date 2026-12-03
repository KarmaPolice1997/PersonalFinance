using System.Globalization;
using AtomFinance.WinUI.Helpers;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class FormattersTests
{
    [Theory]
    [InlineData("en-US")]
    [InlineData("vi-VN")]
    public void Currency_Compact_Percent_And_InputNumber_AreCultureIndependent(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = CultureInfo.CreateSpecificCulture(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;

            Assert.Equal("15.000.000đ", Formatters.Currency(15_000_000m));
            Assert.Equal("1.500.000đ", Formatters.Currency(1_500_000m));
            Assert.Equal("$1,250.50", Formatters.Currency(1_250.5m, "USD"));
            Assert.Equal("5.02M", Formatters.CompactCurrency(5_020_000m));
            Assert.Equal("13.7%", Formatters.Percent(13.7m));
            Assert.Equal("15.000.000", Formatters.InputNumber(15_000_000m));
            Assert.Equal("12.345.678,9", Formatters.InputNumber(12_345_678.9m));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("500", "500")]
    [InlineData("1500", "1.5K")]
    [InlineData("2500000", "2.5M")]
    [InlineData("3000000000", "3B")]
    [InlineData("-2500000", "-2.5M")]
    public void CompactCurrency_ScalesAndPreservesSign(string rawAmount, string expected)
    {
        decimal amount = decimal.Parse(rawAmount, CultureInfo.InvariantCulture);
        Assert.Equal(expected, Formatters.CompactCurrency(amount));
    }

    [Fact]
    public void RelativeDate_FormatsTodayYesterdayAndOlderDates()
    {
        DateTime today = DateTime.Today.AddHours(9).AddMinutes(30);
        DateTime yesterday = DateTime.Today.AddDays(-1).AddHours(18).AddMinutes(5);
        var older = new DateTime(2025, 1, 15, 14, 20, 0);

        Assert.Equal("Hôm nay, 09:30", Formatters.RelativeDate(today));
        Assert.Equal("Hôm qua, 18:05", Formatters.RelativeDate(yesterday));
        Assert.Equal("15/01/2025 14:20", Formatters.RelativeDate(older));
    }

    [Theory]
    [InlineData("50,000", "50000")]
    [InlineData("1.500.000 đ", "1500000")]
    [InlineData("2,500,000 VND", "2500000")]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("1,234.56", "1234.56")]
    public void TryParseCurrency_ValidInputs_ParseExpectedDecimal(string input, string expectedRaw)
    {
        decimal expected = decimal.Parse(expectedRaw, CultureInfo.InvariantCulture);
        Assert.True(Formatters.TryParseCurrency(input, out decimal actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-number")]
    public void TryParseCurrency_InvalidInputs_ReturnFalse(string? input)
    {
        Assert.False(Formatters.TryParseCurrency(input, out _));
    }

    [Theory]
    [InlineData("15000000", "15.000.000")]
    [InlineData("12345678.9", "12.345.678,9")]
    [InlineData("1234.56", "1.234,56")]
    [InlineData("0.5", "0,5")]
    [InlineData("0.125", "0,1250")]
    [InlineData("12.345", "12,3450")]
    [InlineData("-2500.75", "-2.500,75")]
    public void InputNumber_FormatsAndRoundTripsWithTryParseCurrency(string rawAmount, string expectedFormatted)
    {
        decimal amount = decimal.Parse(rawAmount, CultureInfo.InvariantCulture);
        string formatted = Formatters.InputNumber(amount);

        Assert.Equal(expectedFormatted, formatted);
        Assert.True(Formatters.TryParseCurrency(formatted, out decimal parsed));
        Assert.Equal(amount, parsed);
    }
}
