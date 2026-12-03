using System.Globalization;

namespace AtomFinance.WinUI.Helpers;

public static class CurrencyParser
{
    public static bool TryParse(string? input, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        string s = input.Trim().Replace(" ", "").Replace("đ", "").Replace("VND", "", StringComparison.OrdinalIgnoreCase);

        // If string contains both '.' and ',', whichever appears last is the decimal separator
        int lastDot = s.LastIndexOf('.');
        int lastComma = s.LastIndexOf(',');

        if (lastDot >= 0 && lastComma >= 0)
        {
            if (lastDot > lastComma)
            {
                s = s.Replace(",", "");
            }
            else
            {
                s = s.Replace(".", "").Replace(",", ".");
            }
        }
        else if (lastComma >= 0)
        {
            // Check if comma is a thousand separator (e.g., 50,000 or 1,000,000)
            int digitsAfter = s.Length - lastComma - 1;
            if (digitsAfter == 3 && s.Count(c => c == ',') >= 1)
                s = s.Replace(",", "");
            else
                s = s.Replace(",", ".");
        }
        else if (lastDot >= 0)
        {
            int digitsAfter = s.Length - lastDot - 1;
            if (digitsAfter == 3 && s.Count(c => c == '.') >= 1)
                s = s.Replace(".", "");
        }

        return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out amount);
    }
}
