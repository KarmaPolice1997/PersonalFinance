using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using AtomFinance.WinUI.Services;

namespace AtomFinance.WinUI.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private const string RightPanelWidthKey = "Dashboard_RightPanelWidth";
    private const string BalanceCardWidthKey = "Dashboard_BalanceCardWidth";
    private const string TopSectionHeightKey = "Dashboard_TopSectionHeight";

    public const double DefaultRightPanelWidth = 380;
    public const double DefaultBalanceCardWidth = 300;
    public const double DefaultTopSectionHeight = 252;

    private readonly IDialogService _dialogService;
    private readonly ShellViewModel _shellViewModel;
    private string _defaultChartTooltipText = "0đ";
    private double _currentPlotHeight = 116;
    private string _readNotificationsFingerprint = string.Empty;

    public event EventHandler? WeeklyActivityUpdated;
    public event EventHandler? LayoutResetRequested;

    public double RightPanelWidth { get; private set; } = DefaultRightPanelWidth;
    public double BalanceCardWidth { get; private set; } = DefaultBalanceCardWidth;
    public double TopSectionHeight { get; private set; } = DefaultTopSectionHeight;

    [ObservableProperty] public partial string TotalBalanceText { get; set; } = "0đ";
    [ObservableProperty] public partial string GrowthText { get; set; } = "+0.0%";
    [ObservableProperty] public partial string GrowthGlyph { get; set; } = "\uE70E";
    [ObservableProperty] public partial Tone GrowthTone { get; set; } = Tone.Positive;
    [ObservableProperty] public partial string SpentAmountText { get; set; } = "0đ";
    [ObservableProperty] public partial string SpentTargetText { get; set; } = "/ 15.000.000đ";
    [ObservableProperty] public partial string MemberLevel { get; set; } = "Mới bắt đầu";
    [ObservableProperty] public partial string BudgetInsightText { get; set; } = string.Empty;
    [ObservableProperty] public partial string BudgetInsightGlyph { get; set; } = "\uE73E";
    [ObservableProperty] public partial Tone BudgetInsightTone { get; set; } = Tone.Positive;
    [ObservableProperty] public partial double LimitPercentage { get; set; } = 0;
    [ObservableProperty] public partial string ChartTooltipText { get; set; } = "0đ";
    [ObservableProperty] public partial string SearchText { get; set; } = string.Empty;
    [ObservableProperty] public partial Visibility UnreadBadgeVisibility { get; set; } = Visibility.Collapsed;

    public ObservableCollection<TransactionItem> RecentTransactions { get; } = new();
    public ObservableCollection<DailyActivityItem> WeeklyActivities { get; } = new();
    public ObservableCollection<NotificationItem> Notifications { get; } = new();

    public DashboardViewModel(IFinanceService financeService, IDialogService dialogService, ShellViewModel shellViewModel)
        : base(financeService)
    {
        _dialogService = dialogService;
        _shellViewModel = shellViewModel;
        LoadLayoutSettings();
        RefreshData();
    }

    protected override void OnDataRefreshed() => RefreshData();

    partial void OnSearchTextChanged(string value) => RefreshRecentTransactions();

    public void RefreshData()
    {
        DateTime now = DateTime.Now;
        var startOfMonth = new DateTime(now.Year, now.Month, 1);
        var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);

        var summary = FinanceService.GetSummary(startOfMonth, endOfMonth);
        decimal monthlyTarget = FinanceService.GetMonthlyBudget();
        var display = DashboardSummaryBuilder.Build(summary, monthlyTarget);

        TotalBalanceText = display.TotalBalanceText;
        GrowthText = display.GrowthText;
        GrowthGlyph = display.GrowthGlyph;
        GrowthTone = display.GrowthTone;
        SpentAmountText = display.SpentAmountText;
        SpentTargetText = display.SpentTargetText;
        MemberLevel = display.MemberLevel;
        BudgetInsightText = display.BudgetInsightText;
        BudgetInsightGlyph = display.BudgetInsightGlyph;
        BudgetInsightTone = display.BudgetInsightTone;
        LimitPercentage = display.LimitPercentage;

        RefreshRecentTransactions();
        decimal weekTotal = ComputeWeeklyActivity();

        Notifications.Clear();
        var notifications = NotificationBuilder.Build(
            summary.TotalExpense,
            monthlyTarget,
            display.Ratio,
            weekTotal,
            FinanceService.GetAllAccounts(),
            FinanceService.GetTransactions().FirstOrDefault());

        foreach (var item in notifications)
        {
            Notifications.Add(item);
        }
        UnreadBadgeVisibility = Notifications.Count > 0 &&
            BuildNotificationsFingerprint(Notifications) != _readNotificationsFingerprint
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void RefreshRecentTransactions()
    {
        RecentTransactions.Clear();
        var allCategories = FinanceService.GetAllCategories().ToDictionary(c => c.Id, c => c.Name);

        string? keyword = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim();
        var latestTransactions = FinanceService.GetTransactions(keyword: keyword).Take(6).ToList();

        foreach (var t in latestTransactions)
        {
            string catName = (t.CategoryId != null && allCategories.TryGetValue(t.CategoryId, out var name))
                ? name
                : (t.Type == TransactionType.Transfer ? "Chuyển tiền" : "Khác");

            string title = string.IsNullOrWhiteSpace(t.Note) ? catName : t.Note;
            string dateStr = Formatters.RelativeDate(t.TransactionDate);
            var visual = DisplayHelpers.GetTransactionVisual(t.Type, t.Amount);

            RecentTransactions.Add(new TransactionItem(
                t.Id, title, dateStr, visual.AmountText, visual.Tone, visual.Glyph, t));
        }
    }

    private decimal ComputeWeeklyActivity()
    {
        WeeklyActivities.Clear();
        DateTime today = DateTime.Today;
        var weekTx = FinanceService.GetTransactions(fromDate: today.AddDays(-6), toDate: today);
        var result = WeeklyActivityBuilder.Build(weekTx, today, _currentPlotHeight);

        foreach (var day in result.Days)
        {
            WeeklyActivities.Add(new DailyActivityItem(
                day.DayName,
                day.FullDateLabel,
                day.Amount,
                day.AmountText,
                day.NormalizedValue,
                day.BarHeight,
                day.BarOpacity,
                day.IsToday));
        }

        _defaultChartTooltipText = result.DefaultTooltipText;
        ChartTooltipText = _defaultChartTooltipText;
        WeeklyActivityUpdated?.Invoke(this, EventArgs.Empty);
        return result.WeekTotal;
    }

    public void UpdateChartPlotHeight(double plotHeight)
    {
        if (plotHeight <= 0) return;

        _currentPlotHeight = plotHeight;
        double maxBarHeight = WeeklyActivityBuilder.GetMaxBarHeight(plotHeight);
        foreach (var item in WeeklyActivities)
        {
            item.BarHeight = WeeklyActivityBuilder.CalculateBarHeight(item.NormalizedValue, maxBarHeight);
        }
    }

    public void SetHoveredDay(DailyActivityItem? item)
    {
        ChartTooltipText = item is null
            ? _defaultChartTooltipText
            : $"{item.DayName} ({item.FullDateLabel}): {item.AmountText}";
    }

    private void LoadLayoutSettings()
    {
        RightPanelWidth = LoadClampedSetting(RightPanelWidthKey, DefaultRightPanelWidth, 280, 560);
        BalanceCardWidth = LoadClampedSetting(BalanceCardWidthKey, DefaultBalanceCardWidth, 230, 440);
        TopSectionHeight = LoadClampedSetting(TopSectionHeightKey, DefaultTopSectionHeight, 210, 380);
    }

    private double LoadClampedSetting(string key, double fallback, double min, double max)
    {
        string raw = FinanceService.GetSetting(key, string.Empty);
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? Math.Clamp(value, min, max)
            : fallback;
    }

    public void SaveRightPanelWidth(double width)
    {
        RightPanelWidth = Math.Clamp(width, 280, 560);
        FinanceService.SetSetting(RightPanelWidthKey, RightPanelWidth.ToString("0.#", CultureInfo.InvariantCulture));
    }

    public void SaveBalanceCardWidth(double width)
    {
        BalanceCardWidth = Math.Clamp(width, 230, 440);
        FinanceService.SetSetting(BalanceCardWidthKey, BalanceCardWidth.ToString("0.#", CultureInfo.InvariantCulture));
    }

    public void SaveTopSectionHeight(double height)
    {
        TopSectionHeight = Math.Clamp(height, 210, 380);
        FinanceService.SetSetting(TopSectionHeightKey, TopSectionHeight.ToString("0.#", CultureInfo.InvariantCulture));
    }

    [RelayCommand]
    public void ResetLayout()
    {
        SaveRightPanelWidth(DefaultRightPanelWidth);
        SaveBalanceCardWidth(DefaultBalanceCardWidth);
        SaveTopSectionHeight(DefaultTopSectionHeight);
        LayoutResetRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void MarkNotificationsRead()
    {
        _readNotificationsFingerprint = BuildNotificationsFingerprint(Notifications);
        UnreadBadgeVisibility = Visibility.Collapsed;
    }

    private static string BuildNotificationsFingerprint(IEnumerable<NotificationItem> items) =>
        string.Join("\n", items.Select(n => $"{(int)n.Tone}|{n.Title}|{n.Message}|{n.TimeText}"));

    [RelayCommand]
    public void GoToTransactions() => _shellViewModel.NavigateToTransactionsWithSearch(SearchText);

    [RelayCommand]
    public void GoToAccounts() => _shellViewModel.NavigateTo("Accounts");

    [RelayCommand]
    public async Task EditMonthlyBudgetAsync() => await _dialogService.ShowMonthlyBudgetDialogAsync();
}
