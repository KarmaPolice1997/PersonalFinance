using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class DashboardBuildersTests
{
    [Fact]
    public void DashboardSummaryBuilder_HandlesPositiveNegativeAndZeroIncome()
    {
        var positive = DashboardSummaryBuilder.Build(
            new FinancialSummary { TotalAssets = 50_000_000m, TotalIncome = 10_000_000m, TotalExpense = 4_000_000m },
            15_000_000m);
        Assert.Equal("+60.0% tháng này", positive.GrowthText);
        Assert.Equal("50.000.000đ", positive.TotalBalanceText);
        Assert.Equal("4Mđ", positive.SpentAmountText);
        Assert.Equal("/ 15Mđ", positive.SpentTargetText);
        Assert.Equal(Tone.Positive, positive.GrowthTone);
        Assert.Equal(Tone.Positive, positive.BudgetInsightTone);
        Assert.StartsWith("Chi tiêu hợp lý", positive.MemberLevel);

        var expenseOnly = DashboardSummaryBuilder.Build(
            new FinancialSummary { TotalAssets = 10_000_000m, TotalIncome = 0m, TotalExpense = 5_020_000m },
            10_000_000m);
        Assert.Equal("-5.02M tháng này", expenseOnly.GrowthText);
        Assert.Equal("5.02Mđ", expenseOnly.SpentAmountText);
        Assert.Equal(Tone.Negative, expenseOnly.GrowthTone);
        Assert.StartsWith("Chi tiêu hợp lý", expenseOnly.MemberLevel);

        var nearLimit = DashboardSummaryBuilder.Build(
            new FinancialSummary { TotalAssets = 10_000_000m, TotalIncome = 0m, TotalExpense = 9_500_000m },
            10_000_000m);
        Assert.Equal(Tone.Negative, nearLimit.BudgetInsightTone);
        Assert.StartsWith("Sắp chạm hạn mức", nearLimit.MemberLevel);

        var zero = DashboardSummaryBuilder.Build(
            new FinancialSummary { TotalAssets = 0m, TotalIncome = 0m, TotalExpense = 0m },
            15_000_000m);
        Assert.Equal("0.0% tháng này", zero.GrowthText);
        Assert.Equal(Tone.Positive, zero.GrowthTone);
    }

    [Fact]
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

        Assert.Equal(7, result.Days.Count);
        Assert.Equal(1_500_000m, result.WeekTotal);
        Assert.True(result.Days[6].IsToday);
        Assert.Equal(1.0, result.Days[4].NormalizedValue, tolerance: 0.001);
        Assert.Equal(0.5, result.Days[6].NormalizedValue, tolerance: 0.001);
        Assert.Equal(100.0, result.Days[4].BarHeight, tolerance: 0.001);
        Assert.StartsWith("Hôm nay:", result.DefaultTooltipText);
    }

    [Fact]
    public void NotificationBuilder_CreatesBudgetLowBalanceWeeklyAndLatestNotifications()
    {
        Account[] accounts =
        [
            new() { Id = "a1", Name = "Ví cạn", CurrentBalance = 150_000m },
            new() { Id = "a2", Name = "Ví đủ", CurrentBalance = 5_000_000m }
        ];
        var latest = new Transaction { Note = "Cà phê sáng", Amount = 45_000m, Type = TransactionType.Expense };

        var items = NotificationBuilder.Build(13_000_000m, 15_000_000m, 13.0 / 15.0, 2_000_000m, accounts, latest);

        Assert.Equal(4, items.Count);
        Assert.Equal(Tone.Negative, items[0].Tone);
        Assert.Equal(Tone.Warning, items[1].Tone);
        Assert.Equal("Số dư thấp: Ví cạn", items[1].Title);
        Assert.Equal(Tone.Info, items[2].Tone);
        Assert.Equal(Tone.Negative, items[3].Tone);
        Assert.Equal("Cà phê sáng", items[3].Title);
    }
}
