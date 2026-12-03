using AtomFinance.WinUI.Models;

namespace AtomFinance.WinUI.Helpers;

public readonly record struct TransactionVisual(string Sign, string AmountText, string Glyph, Tone Tone);

public static class DisplayHelpers
{
    public static TransactionVisual GetTransactionVisual(TransactionType type, decimal amount, string currency = "VND") => type switch
    {
        TransactionType.Income => new("+", $"+{Formatters.Currency(amount, currency)}", "\uE73E", Tone.Positive),
        TransactionType.Transfer => new(string.Empty, Formatters.Currency(amount, currency), "\uE8AB", Tone.Info),
        _ => new("-", $"-{Formatters.Currency(amount, currency)}", "\uE719", Tone.Negative)
    };

    public static (Tone Tone, string Glyph) GetBudgetInsightVisual(decimal remaining, double ratio)
    {
        if (remaining <= 0m || ratio >= 0.85)
            return (Tone.Negative, "\uE7BA");
        if (ratio >= 0.6)
            return (Tone.Info, "\uE946");
        return (Tone.Positive, "\uE73E");
    }

    public static string GetAccountTypeName(AccountType type) => type switch
    {
        AccountType.Cash => "Tiền mặt",
        AccountType.Bank => "Ngân hàng",
        AccountType.CreditCard => "Thẻ tín dụng",
        AccountType.EWallet => "Ví điện tử",
        AccountType.Savings => "Sổ tiết kiệm",
        _ => type.ToString()
    };
}
