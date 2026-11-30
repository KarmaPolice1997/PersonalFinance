using System.Globalization;
using AtomFinance.WinUI.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class FormattersTests
{
    [TestMethod]
    [DataRow("en-US")]
    [DataRow("vi-VN")]
    public void Currency_Compact_Percent_And_InputNumber_AreCultureIndependent(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = CultureInfo.CreateSpecificCulture(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;

            Assert.AreEqual("15.000.000đ", Formatters.Currency(15_000_000m));
            Assert.AreEqual("1.500.000đ", Formatters.Currency(1_500_000m));
            Assert.AreEqual("$1,250.50", Formatters.Currency(1_250.5m, "USD"));
            Assert.AreEqual("5.02M", Formatters.CompactCurrency(5_020_000m));
            Assert.AreEqual("13.7%", Formatters.Percent(13.7m));
            Assert.AreEqual("15.000.000", Formatters.InputNumber(15_000_000m));
            Assert.AreEqual("12.345.678,9", Formatters.InputNumber(12_345_678.9m));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [TestMethod]
    [DataRow("0", "0")]
    [DataRow("500", "500")]
    [DataRow("1500", "1.5K")]
    [DataRow("2500000", "2.5M")]
    [DataRow("3000000000", "3B")]
    [DataRow("-2500000", "-2.5M")]
    public void CompactCurrency_ScalesAndPreservesSign(string rawAmount, string expected)
    {
        decimal amount = decimal.Parse(rawAmount, CultureInfo.InvariantCulture);
        Assert.AreEqual(expected, Formatters.CompactCurrency(amount));
    }

    [TestMethod]
    public void RelativeDate_FormatsTodayYesterdayAndOlderDates()
    {
        DateTime today = DateTime.Today.AddHours(9).AddMinutes(30);
        DateTime yesterday = DateTime.Today.AddDays(-1).AddHours(18).AddMinutes(5);
        var older = new DateTime(2025, 1, 15, 14, 20, 0);

        Assert.AreEqual("Hôm nay, 09:30", Formatters.RelativeDate(today));
        Assert.AreEqual("Hôm qua, 18:05", Formatters.RelativeDate(yesterday));
        Assert.AreEqual("15/01/2025 14:20", Formatters.RelativeDate(older));
    }

    [TestMethod]
    [DataRow("50,000", "50000")]
    [DataRow("1.500.000 đ", "1500000")]
    [DataRow("2,500,000 VND", "2500000")]
    [DataRow("1.234,56", "1234.56")]
    [DataRow("1,234.56", "1234.56")]
    public void TryParseCurrency_ValidInputs_ParseExpectedDecimal(string input, string expectedRaw)
    {
        decimal expected = decimal.Parse(expectedRaw, CultureInfo.InvariantCulture);
        Assert.IsTrue(Formatters.TryParseCurrency(input, out decimal actual));
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("not-a-number")]
    public void TryParseCurrency_InvalidInputs_ReturnFalse(string? input)
    {
        Assert.IsFalse(Formatters.TryParseCurrency(input, out _));
    }

    [TestMethod]
    [DataRow("15000000", "15.000.000")]
    [DataRow("12345678.9", "12.345.678,9")]
    [DataRow("1234.56", "1.234,56")]
    [DataRow("0.5", "0,5")]
    [DataRow("0.125", "0,1250")]
    [DataRow("12.345", "12,3450")]
    [DataRow("-2500.75", "-2.500,75")]
    public void InputNumber_FormatsAndRoundTripsWithTryParseCurrency(string rawAmount, string expectedFormatted)
    {
        decimal amount = decimal.Parse(rawAmount, CultureInfo.InvariantCulture);
        string formatted = Formatters.InputNumber(amount);

        Assert.AreEqual(expectedFormatted, formatted);
        Assert.IsTrue(Formatters.TryParseCurrency(formatted, out decimal parsed));
        Assert.AreEqual(amount, parsed);
    }
}
