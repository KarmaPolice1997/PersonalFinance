using AtomFinance.WinUI.Helpers;

namespace AtomFinance.WinUI.Models;

public class Account
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public AccountType Type { get; set; } = AccountType.Cash;
    public decimal InitialBalance { get; set; }
    public decimal CurrentBalance { get; set; }
    public string Currency { get; set; } = "VND";
    public string Description { get; set; } = string.Empty;

    public override string ToString() => $"{Name} ({Formatters.Currency(CurrentBalance, Currency)})";
}
