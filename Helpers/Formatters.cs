using System.Globalization;

namespace AtomFinance.WinUI.Helpers;

public static class Formatters
{
    private static readonly NumberFormatInfo VndNumberFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ",",
        NumberGroupSizes = [3],
        NegativeSign = "-"
    };

    public static string Currency(decimal amount, string currency = "VND")
    {
        if (string.Equals(currency, "USD", StringComparison.OrdinalIgnoreCase))
            return amount.ToString("C2", CultureInfo.CreateSpecificCulture("en-US"));

        return $"{amount:N0} đ";
    }

    public static string InputNumber(decimal amount) =>
        amount.ToString("#,##0.############################", VndNumberFormat);

    public static string CompactCurrency(decimal amount)
    {
        string sign = amount < 0m ? "-" : string.Empty;
        decimal abs = Math.Abs(amount);

        if (abs >= 1_000_000_000m)
            return $"{sign}{abs / 1_000_000_000m:0.##}B";
        if (abs >= 1_000_000m)
            return $"{sign}{abs / 1_000_000m:0.##}M";
        if (abs >= 1_000m)
            return $"{sign}{abs / 1_000m:0.##}K";
        return $"{sign}{abs:N0}";
    }

    public static string RelativeDate(DateTime dt)
    {
        var today = DateTime.Today;
        if (dt.Date == today)
            return $"Hôm nay, {dt:HH:mm}";
        if (dt.Date == today.AddDays(-1))
            return $"Hôm qua, {dt:HH:mm}";
        return dt.ToString("dd/MM/yyyy HH:mm");
    }

    public static bool TryParseCurrency(string? input, out decimal amount) =>
        CurrencyParser.TryParse(input, out amount);
}
