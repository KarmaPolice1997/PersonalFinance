using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class DisplayHelpersTests
{
    [Fact]
    public void GetTransactionVisual_MapsAllTransactionTypes()
    {
        var income = DisplayHelpers.GetTransactionVisual(TransactionType.Income, 1_000_000m);
        Assert.Equal("+", income.Sign);
        Assert.Equal("+1.000.000đ", income.AmountText);
        Assert.Equal("\uE73E", income.Glyph);
        Assert.Equal(Tone.Positive, income.Tone);

        var expense = DisplayHelpers.GetTransactionVisual(TransactionType.Expense, 250_000m);
        Assert.Equal("-", expense.Sign);
        Assert.Equal("-250.000đ", expense.AmountText);
        Assert.Equal("\uE719", expense.Glyph);
        Assert.Equal(Tone.Negative, expense.Tone);

        var transfer = DisplayHelpers.GetTransactionVisual(TransactionType.Transfer, 500_000m);
        Assert.Equal(string.Empty, transfer.Sign);
        Assert.Equal("500.000đ", transfer.AmountText);
        Assert.Equal("\uE8AB", transfer.Glyph);
        Assert.Equal(Tone.Info, transfer.Tone);
    }

    [Fact]
    public void GetBudgetInsightVisual_MapsAllThresholds()
    {
        Assert.Equal((Tone.Positive, "\uE73E"), DisplayHelpers.GetBudgetInsightVisual(10_000_000m, 0.30));
        Assert.Equal((Tone.Info, "\uE946"), DisplayHelpers.GetBudgetInsightVisual(4_000_000m, 0.70));
        Assert.Equal((Tone.Negative, "\uE7BA"), DisplayHelpers.GetBudgetInsightVisual(1_000_000m, 0.90));
        Assert.Equal((Tone.Negative, "\uE7BA"), DisplayHelpers.GetBudgetInsightVisual(0m, 1.0));
        Assert.Equal((Tone.Negative, "\uE7BA"), DisplayHelpers.GetBudgetInsightVisual(-50_000m, 1.05));
    }

    [Fact]
    public void GetAccountTypeName_LocalizesAllAccountTypes()
    {
        foreach (AccountType type in Enum.GetValues<AccountType>())
        {
            string localized = DisplayHelpers.GetAccountTypeName(type);
            Assert.False(string.IsNullOrWhiteSpace(localized));
            Assert.NotEqual(type.ToString(), localized);
        }
    }
}
