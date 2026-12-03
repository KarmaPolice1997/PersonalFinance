using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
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
    private readonly DispatcherQueueTimer? _searchDebounceTimer;
    private Dictionary<string, Account> _cachedAccounts = new();
    private Dictionary<string, string> _cachedCategories = new();
    private List<Transaction> _cachedTransactions = [];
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
        _searchDebounceTimer = CreateDebounceTimer(RefreshRecentTransactions);
        LoadLayoutSettings();
        RefreshData();
    }

    protected override void OnDataRefreshed() => RefreshData();

    partial void OnSearchTextChanged(string value) =>
        TriggerDebounced(_searchDebounceTimer, RefreshRecentTransactions);

    public void RefreshData()
    {
        _searchDebounceTimer?.Stop();

        DateTime now = DateTime.Now;
        var startOfMonth = new DateTime(now.Year, now.Month, 1);
        var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);

        var allAccounts = FinanceService.GetAllAccounts();
        _cachedAccounts = allAccounts.ToDictionary(a => a.Id);
        _cachedCategories = FinanceService.GetAllCategories().ToDictionary(c => c.Id, c => c.Name);
        _cachedTransactions = FinanceService.GetTransactions();

        var monthTransactions = _cachedTransactions
            .Where(t => t.TransactionDate.Date >= startOfMonth.Date && t.TransactionDate.Date <= endOfMonth.Date);
        var summary = new FinancialSummary
        {
            TotalAssets = allAccounts.Sum(a => a.CurrentBalance),
            TotalIncome = monthTransactions.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount),
            TotalExpense = monthTransactions.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount)
        };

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
            allAccounts,
            _cachedTransactions.FirstOrDefault());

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

        string? keyword = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim();
        IEnumerable<Transaction> query = _cachedTransactions;
        if (keyword != null)
        {
            query = query.Where(t => MatchesKeyword(t, keyword));
        }

        foreach (var t in query.Take(6))
        {
            string catName = (t.CategoryId != null && _cachedCategories.TryGetValue(t.CategoryId, out var name))
                ? name
                : (t.Type == TransactionType.Transfer ? "Chuyển tiền" : "Khác");

            string title = string.IsNullOrWhiteSpace(t.Note) ? catName : t.Note;
            string dateStr = Formatters.RelativeDate(t.TransactionDate);
            var visual = DisplayHelpers.GetTransactionVisual(t.Type, t.Amount);

            RecentTransactions.Add(new TransactionItem(
                t.Id, title, dateStr, visual.AmountText, visual.Tone, visual.Glyph, t));
        }
    }

    private bool MatchesKeyword(Transaction t, string kw)
    {
        if (t.Note.Contains(kw, StringComparison.OrdinalIgnoreCase))
            return true;

        if (t.CategoryId != null && _cachedCategories.TryGetValue(t.CategoryId, out var catName) &&
            catName.Contains(kw, StringComparison.OrdinalIgnoreCase))
            return true;

        return t.SourceAccountId != null &&
               _cachedAccounts.TryGetValue(t.SourceAccountId, out var acc) &&
               acc.Name.Contains(kw, StringComparison.OrdinalIgnoreCase);
    }

    private decimal ComputeWeeklyActivity()
    {
        WeeklyActivities.Clear();
        DateTime today = DateTime.Today;
        DateTime fromDate = today.AddDays(-6);
        var weekTx = _cachedTransactions.Where(t => t.TransactionDate.Date >= fromDate && t.TransactionDate.Date <= today);
        var result = WeeklyActivityBuilder.Build(weekTx, today, _currentPlotHeight);

        foreach (var day in result.Days)
        {
            WeeklyActivities.Add(new DailyActivityItem(
                day.DayName,
                day.FullDateLabel,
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
        RightPanelWidth = LoadClampedSetting(RightPanelWidthKey, DefaultRightPanelWidth, DashboardLayout.RightPanelMinWidth, DashboardLayout.RightPanelMaxWidth);
        BalanceCardWidth = LoadClampedSetting(BalanceCardWidthKey, DefaultBalanceCardWidth, DashboardLayout.BalanceMinWidth, DashboardLayout.BalanceMaxWidth);
        TopSectionHeight = LoadClampedSetting(TopSectionHeightKey, DefaultTopSectionHeight, DashboardLayout.TopSectionMinHeight, DashboardLayout.TopSectionMaxHeight);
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
        RightPanelWidth = Math.Clamp(width, DashboardLayout.RightPanelMinWidth, DashboardLayout.RightPanelMaxWidth);
        FinanceService.SetSetting(RightPanelWidthKey, RightPanelWidth.ToString("0.#", CultureInfo.InvariantCulture));
    }

    public void SaveBalanceCardWidth(double width)
    {
        BalanceCardWidth = Math.Clamp(width, DashboardLayout.BalanceMinWidth, DashboardLayout.BalanceMaxWidth);
        FinanceService.SetSetting(BalanceCardWidthKey, BalanceCardWidth.ToString("0.#", CultureInfo.InvariantCulture));
    }

    public void SaveTopSectionHeight(double height)
    {
        TopSectionHeight = Math.Clamp(height, DashboardLayout.TopSectionMinHeight, DashboardLayout.TopSectionMaxHeight);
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
