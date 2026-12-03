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

        return $"{amount.ToString("N0", VndNumberFormat)}đ";
    }

    public static string InputNumber(decimal amount)
    {
        string formatted = amount.ToString("#,##0.############################", VndNumberFormat);
        // A single comma followed by 3 digits (e.g. "0,125") is parsed by CurrencyParser as a thousands separator.
        int comma = formatted.IndexOf(',');
        return comma >= 0 && !formatted.Contains('.') && formatted.Length - comma - 1 == 3
            ? formatted + "0"
            : formatted;
    }

    public static string Percent(decimal value, bool fixedOneDecimal = true) =>
        value.ToString(fixedOneDecimal ? "0.0" : "0.#", CultureInfo.InvariantCulture) + "%";

    public static string CompactCurrency(decimal amount)
    {
        string sign = amount < 0m ? "-" : string.Empty;
        decimal abs = Math.Abs(amount);

        if (abs >= 1_000_000_000m)
            return string.Create(CultureInfo.InvariantCulture, $"{sign}{abs / 1_000_000_000m:0.##}B");
        if (abs >= 1_000_000m)
            return string.Create(CultureInfo.InvariantCulture, $"{sign}{abs / 1_000_000m:0.##}M");
        if (abs >= 1_000m)
            return string.Create(CultureInfo.InvariantCulture, $"{sign}{abs / 1_000m:0.##}K");
        return $"{sign}{abs.ToString("N0", VndNumberFormat)}";
    }

    public static string RelativeDate(DateTime dt)
    {
        var today = DateTime.Today;
        if (dt.Date == today)
            return string.Create(CultureInfo.InvariantCulture, $"Hôm nay, {dt:HH:mm}");
        if (dt.Date == today.AddDays(-1))
            return string.Create(CultureInfo.InvariantCulture, $"Hôm qua, {dt:HH:mm}");
        return dt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    public static bool TryParseCurrency(string? input, out decimal amount) =>
        CurrencyParser.TryParse(input, out amount);
}
