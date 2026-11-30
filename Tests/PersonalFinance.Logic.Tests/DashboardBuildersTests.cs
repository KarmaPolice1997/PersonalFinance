using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class DashboardBuildersTests
{
    [TestMethod]
    public void DashboardSummaryBuilder_HandlesPositiveNegativeAndZeroIncome()
    {
        var positive = DashboardSummaryBuilder.Build(
            new FinancialSummary { TotalAssets = 50_000_000m, TotalIncome = 10_000_000m, TotalExpense = 4_000_000m },
            15_000_000m);
        Assert.AreEqual("+60.0% tháng này", positive.GrowthText);
        Assert.AreEqual("50.000.000đ", positive.TotalBalanceText);
        Assert.AreEqual("4Mđ", positive.SpentAmountText);
        Assert.AreEqual("/ 15Mđ", positive.SpentTargetText);
        Assert.AreEqual(Tone.Positive, positive.GrowthTone);
        Assert.AreEqual(Tone.Positive, positive.BudgetInsightTone);
        Assert.IsTrue(positive.MemberLevel.StartsWith("Chi tiêu hợp lý"));

        var expenseOnly = DashboardSummaryBuilder.Build(
            new FinancialSummary { TotalAssets = 10_000_000m, TotalIncome = 0m, TotalExpense = 5_020_000m },
            10_000_000m);
        Assert.AreEqual("-5.02M tháng này", expenseOnly.GrowthText);
        Assert.AreEqual("5.02Mđ", expenseOnly.SpentAmountText);
        Assert.AreEqual(Tone.Negative, expenseOnly.GrowthTone);
        Assert.IsTrue(expenseOnly.MemberLevel.StartsWith("Chi tiêu hợp lý"));

        var nearLimit = DashboardSummaryBuilder.Build(
            new FinancialSummary { TotalAssets = 10_000_000m, TotalIncome = 0m, TotalExpense = 9_500_000m },
            10_000_000m);
        Assert.AreEqual(Tone.Negative, nearLimit.BudgetInsightTone);
        Assert.IsTrue(nearLimit.MemberLevel.StartsWith("Sắp chạm hạn mức"));

        var zero = DashboardSummaryBuilder.Build(
            new FinancialSummary { TotalAssets = 0m, TotalIncome = 0m, TotalExpense = 0m },
            15_000_000m);
        Assert.AreEqual("0.0% tháng này", zero.GrowthText);
        Assert.AreEqual(Tone.Positive, zero.GrowthTone);
    }

    [TestMethod]
    public void WeeklyActivityBuilder_BuildsSevenDayWindowWithMaxNormalization()
    {
        var today = new DateTime(2026, 11, 30);
        Transaction[] txs =
        [
            new() { TransactionDate = today.AddDays(-2), Amount = 1_000_000m, Type = TransactionType.Expense },
            new() { TransactionDate = today, Amount = 500_000m, Type = TransactionType.Expense },
            new() { TransactionDate = today, Amount = 9_000_000m, Type = TransactionType.Income }
        ];

        var result = WeeklyActivityBuilder.Build(txs, today, 128);

        Assert.AreEqual(7, result.Days.Count);
        Assert.AreEqual(1_500_000m, result.WeekTotal);
        Assert.IsTrue(result.Days[6].IsToday);
        Assert.AreEqual(1.0, result.Days[4].NormalizedValue, 0.001);
        Assert.AreEqual(0.5, result.Days[6].NormalizedValue, 0.001);
        Assert.AreEqual(100.0, result.Days[4].BarHeight, 0.001);
        Assert.IsTrue(result.DefaultTooltipText.StartsWith("Hôm nay:"));
    }

    [TestMethod]
    public void NotificationBuilder_CreatesBudgetLowBalanceWeeklyAndLatestNotifications()
    {
        Account[] accounts =
        [
            new() { Id = "a1", Name = "Ví cạn", CurrentBalance = 150_000m },
            new() { Id = "a2", Name = "Ví đủ", CurrentBalance = 5_000_000m }
        ];
        var latest = new Transaction { Note = "Cà phê sáng", Amount = 45_000m, Type = TransactionType.Expense };

        var items = NotificationBuilder.Build(13_000_000m, 15_000_000m, 13.0 / 15.0, 2_000_000m, accounts, latest);

        Assert.AreEqual(4, items.Count);
        Assert.AreEqual(Tone.Negative, items[0].Tone);
        Assert.AreEqual(Tone.Warning, items[1].Tone);
        Assert.AreEqual("Số dư thấp: Ví cạn", items[1].Title);
        Assert.AreEqual(Tone.Info, items[2].Tone);
        Assert.AreEqual(Tone.Negative, items[3].Tone);
        Assert.AreEqual("Cà phê sáng", items[3].Title);
    }
}
