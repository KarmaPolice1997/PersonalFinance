using System.Globalization;
using AtomFinance.WinUI.Models;

namespace AtomFinance.WinUI.Helpers;

public sealed record MonthlySummaryDisplay(
    string TotalBalanceText,
    string GrowthText,
    string GrowthGlyph,
    Tone GrowthTone,
    string SpentAmountText,
    string SpentTargetText,
    string MemberLevel,
    string BudgetInsightText,
    string BudgetInsightGlyph,
    Tone BudgetInsightTone,
    double LimitPercentage,
    double Ratio,
    decimal Remaining);

public static class DashboardSummaryBuilder
{
    public static MonthlySummaryDisplay Build(FinancialSummary summary, decimal monthlyTarget)
    {
        decimal monthlyIncome = summary.TotalIncome;
        decimal monthlyExpense = summary.TotalExpense;

        string growthText;
        string growthGlyph;
        Tone growthTone;

        if (monthlyIncome > 0)
        {
            decimal netRate = (monthlyIncome - monthlyExpense) / monthlyIncome * 100m;
            bool isPositive = netRate >= 0;
            string prefix = isPositive ? "+" : string.Empty;
            growthText = $"{prefix}{Formatters.Percent(netRate)} tháng này";
            growthGlyph = isPositive ? "\uE70E" : "\uE70D";
            growthTone = isPositive ? Tone.Positive : Tone.Negative;
        }
        else if (monthlyExpense > 0)
        {
            growthText = $"-{Formatters.CompactCurrency(monthlyExpense)} tháng này";
            growthGlyph = "\uE70D";
            growthTone = Tone.Negative;
        }
        else
        {
            growthText = $"{Formatters.Percent(0m)} tháng này";
            growthGlyph = "\uE70E";
            growthTone = Tone.Positive;
        }

        double ratio = monthlyTarget > 0 ? (double)(monthlyExpense / monthlyTarget) : 0;
        decimal remaining = monthlyTarget - monthlyExpense;
        string levelLabel = remaining < 0m
            ? "Vượt hạn mức chi tiêu"
            : remaining == 0m
                ? "Đã chạm hạn mức"
                : ratio switch
                {
                    < 0.25 => "Tiết kiệm xuất sắc",
                    < 0.6 => "Chi tiêu hợp lý",
                    < 0.85 => "Đạt mức tiêu chuẩn",
                    _ => "Sắp chạm hạn mức"
                };

        string budgetDetail = BuildBudgetRemainingDetail(monthlyTarget, monthlyExpense);
        var (insightTone, insightGlyph) = DisplayHelpers.GetBudgetInsightVisual(remaining, ratio);

        string ratioPercentText = Formatters.Percent((decimal)(ratio * 100), fixedOneDecimal: false);

        return new MonthlySummaryDisplay(
            TotalBalanceText: Formatters.Currency(summary.TotalAssets),
            GrowthText: growthText,
            GrowthGlyph: growthGlyph,
            GrowthTone: growthTone,
            SpentAmountText: Formatters.CompactCurrency(monthlyExpense) + "đ",
            SpentTargetText: "/ " + Formatters.CompactCurrency(monthlyTarget) + "đ",
            MemberLevel: $"{levelLabel} ({ratioPercentText})",
            BudgetInsightText: $"Đã chi {Formatters.Currency(monthlyExpense)} / {Formatters.Currency(monthlyTarget)} ({ratioPercentText}). {budgetDetail}",
            BudgetInsightGlyph: insightGlyph,
            BudgetInsightTone: insightTone,
            LimitPercentage: Math.Min(100, Math.Max(0, ratio * 100)),
            Ratio: ratio,
            Remaining: remaining);
    }

    public static string BuildBudgetRemainingDetail(decimal monthlyTarget, decimal monthlyExpense)
    {
        decimal remaining = monthlyTarget - monthlyExpense;
        return remaining switch
        {
            > 0m => $"Còn có thể chi {Formatters.Currency(remaining)} trước khi đạt hạn mức.",
            0m => "Đã chạm đúng hạn mức chi tiêu tháng này.",
            _ => $"Đã vượt hạn mức {Formatters.Currency(-remaining)} trong tháng này."
        };
    }
}

public sealed record WeeklyActivityDay(
    string DayName,
    string FullDateLabel,
    decimal Amount,
    string AmountText,
    double NormalizedValue,
    double BarHeight,
    double BarOpacity,
    bool IsToday);

public sealed record WeeklyActivityResult(
    IReadOnlyList<WeeklyActivityDay> Days,
    decimal WeekTotal,
    string DefaultTooltipText);

public static class WeeklyActivityBuilder
{
    public static WeeklyActivityResult Build(IEnumerable<Transaction> transactions, DateTime today, double plotHeight)
    {
        DateTime baseDate = today.Date;
        var days = Enumerable.Range(0, 7)
            .Select(i => baseDate.AddDays(-6 + i))
            .ToList();

        var expenses = transactions
            .Where(t => t.Type == TransactionType.Expense)
            .ToList();

        decimal maxSpend = 0m;
        decimal weekTotal = 0m;
        var dailySpends = new List<(DateTime Date, decimal Spend)>(7);

        foreach (var day in days)
        {
            decimal dayTotal = expenses
                .Where(t => t.TransactionDate.Date == day.Date)
                .Sum(t => t.Amount);

            weekTotal += dayTotal;
            if (dayTotal > maxSpend) maxSpend = dayTotal;
            dailySpends.Add((day, dayTotal));
        }

        double maxBarHeight = GetMaxBarHeight(plotHeight);
        var items = new List<WeeklyActivityDay>(7);

        foreach (var (date, spend) in dailySpends)
        {
            bool isToday = date.Date == baseDate;
            double normalized = maxSpend > 0 ? (double)(spend / maxSpend) : 0.0;
            double height = CalculateBarHeight(normalized, maxBarHeight);
            double opacity = spend <= 0 ? 0.16 : (isToday ? 0.58 : 0.28);

            items.Add(new WeeklyActivityDay(
                GetVietnameseShortDayName(date),
                date.ToString("dd/MM"),
                spend,
                Formatters.Currency(spend),
                normalized,
                height,
                opacity,
                isToday));
        }

        decimal todaySpend = dailySpends.Last().Spend;
        string tooltip = todaySpend > 0
            ? $"Hôm nay: {Formatters.Currency(todaySpend)}"
            : $"7 ngày: {Formatters.Currency(weekTotal)}";

        return new WeeklyActivityResult(items, weekTotal, tooltip);
    }

    public static double GetMaxBarHeight(double plotHeight) =>
        Math.Max(32.0, plotHeight - 28.0);

    public static double CalculateBarHeight(double normalizedValue, double maxBarHeight) =>
        normalizedValue <= 0 ? 4.0 : Math.Max(8.0, normalizedValue * maxBarHeight);

    public static string GetVietnameseShortDayName(DateTime date) => date.DayOfWeek switch
    {
        DayOfWeek.Monday => "T2",
        DayOfWeek.Tuesday => "T3",
        DayOfWeek.Wednesday => "T4",
        DayOfWeek.Thursday => "T5",
        DayOfWeek.Friday => "T6",
        DayOfWeek.Saturday => "T7",
        DayOfWeek.Sunday => "CN",
        _ => date.ToString("ddd", CultureInfo.InvariantCulture)
    };
}

public static class NotificationBuilder
{
    public static List<NotificationItem> Build(
        decimal monthlyExpense,
        decimal monthlyTarget,
        double ratio,
        decimal weekTotal,
        IEnumerable<Account> accounts,
        Transaction? latestTransaction)
    {
        var notifications = new List<NotificationItem>();

        decimal remaining = monthlyTarget - monthlyExpense;
        string budgetDetail = DashboardSummaryBuilder.BuildBudgetRemainingDetail(monthlyTarget, monthlyExpense);
        string ratioPercentText = Formatters.Percent((decimal)(ratio * 100), fixedOneDecimal: false);

        if (ratio >= 0.85)
        {
            notifications.Add(new NotificationItem(
                remaining < 0m ? "Cảnh báo vượt hạn mức chi tiêu" : "Cảnh báo hạn mức chi tiêu",
                $"Bạn đã chi {Formatters.Currency(monthlyExpense)} / {Formatters.Currency(monthlyTarget)} ({ratioPercentText}). {budgetDetail}",
                "Tháng này",
                "\uE7BA",
                Tone.Negative));
        }
        else
        {
            notifications.Add(new NotificationItem(
                "Ngân sách trong tầm kiểm soát",
                $"Đã chi {Formatters.Currency(monthlyExpense)} / {Formatters.Currency(monthlyTarget)} ({ratioPercentText}). {budgetDetail}",
                "Tháng này",
                "\uE73E",
                Tone.Positive));
        }

        foreach (var acc in accounts.Where(a => a.CurrentBalance <= 200_000m))
        {
            notifications.Add(new NotificationItem(
                $"Số dư thấp: {acc.Name}",
                $"Số dư hiện tại chỉ còn {Formatters.Currency(acc.CurrentBalance, acc.Currency)}.",
                "Ví & Tài khoản",
                "\uE7BA",
                Tone.Warning));
        }

        notifications.Add(new NotificationItem(
            "Tổng kết 7 ngày qua",
            $"Tổng chi tiêu 7 ngày gần nhất: {Formatters.Currency(weekTotal)}.",
            "7 ngày qua",
            "\uE9D2",
            Tone.Info));

        if (latestTransaction != null)
        {
            var visual = DisplayHelpers.GetTransactionVisual(latestTransaction.Type, latestTransaction.Amount);
            notifications.Add(new NotificationItem(
                string.IsNullOrWhiteSpace(latestTransaction.Note) ? "Giao dịch mới nhất" : latestTransaction.Note,
                $"{visual.Sign}{Formatters.Currency(latestTransaction.Amount)}",
                Formatters.RelativeDate(latestTransaction.TransactionDate),
                visual.Glyph,
                visual.Tone));
        }

        return notifications;
    }
}
