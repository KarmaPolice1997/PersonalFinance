using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class DisplayHelpersTests
{
    [TestMethod]
    public void GetTransactionVisual_MapsAllTransactionTypes()
    {
        var income = DisplayHelpers.GetTransactionVisual(TransactionType.Income, 1_000_000m);
        Assert.AreEqual("+", income.Sign);
        Assert.AreEqual("+1,000,000 đ", income.AmountText);
        Assert.AreEqual("\uE73E", income.Glyph);
        Assert.AreEqual(Tone.Positive, income.Tone);

        var expense = DisplayHelpers.GetTransactionVisual(TransactionType.Expense, 250_000m);
        Assert.AreEqual("-", expense.Sign);
        Assert.AreEqual("-250,000 đ", expense.AmountText);
        Assert.AreEqual("\uE719", expense.Glyph);
        Assert.AreEqual(Tone.Negative, expense.Tone);

        var transfer = DisplayHelpers.GetTransactionVisual(TransactionType.Transfer, 500_000m);
        Assert.AreEqual(string.Empty, transfer.Sign);
        Assert.AreEqual("500,000 đ", transfer.AmountText);
        Assert.AreEqual("\uE8AB", transfer.Glyph);
        Assert.AreEqual(Tone.Info, transfer.Tone);
    }

    [TestMethod]
    public void GetBudgetInsightVisual_MapsAllThresholds()
    {
        Assert.AreEqual((Tone.Positive, "\uE73E"), DisplayHelpers.GetBudgetInsightVisual(10_000_000m, 0.30));
        Assert.AreEqual((Tone.Info, "\uE946"), DisplayHelpers.GetBudgetInsightVisual(4_000_000m, 0.70));
        Assert.AreEqual((Tone.Negative, "\uE7BA"), DisplayHelpers.GetBudgetInsightVisual(1_000_000m, 0.90));
        Assert.AreEqual((Tone.Negative, "\uE7BA"), DisplayHelpers.GetBudgetInsightVisual(0m, 1.0));
        Assert.AreEqual((Tone.Negative, "\uE7BA"), DisplayHelpers.GetBudgetInsightVisual(-50_000m, 1.05));
    }

    [TestMethod]
    public void GetAccountTypeName_LocalizesAllAccountTypes()
    {
        foreach (AccountType type in Enum.GetValues<AccountType>())
        {
            string localized = DisplayHelpers.GetAccountTypeName(type);
            Assert.IsFalse(string.IsNullOrWhiteSpace(localized));
            Assert.AreNotEqual(type.ToString(), localized, $"AccountType.{type} should be localized to Vietnamese.");
        }
    }
}
