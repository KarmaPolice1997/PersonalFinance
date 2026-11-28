using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using AtomFinance.WinUI.Services;
using AtomFinance.WinUI.Views;
using PersonalFinance.Models;
using PersonalFinance.Services;

namespace AtomFinance.WinUI.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    private readonly ThemeService _themeService;
    private readonly IFinanceService _financeService;
    private readonly DispatcherQueue? _dispatcherQueue;
    private Frame? _contentFrame;

    [ObservableProperty]
    public partial string ActivePage { get; set; } = "Dashboard";

    [ObservableProperty]
    public partial string PendingSearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BillReminderBadgeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Visibility BillReminderBadgeVisibility { get; set; } = Visibility.Collapsed;

    public ShellViewModel(ThemeService themeService, IFinanceService financeService)
    {
        _themeService = themeService;
        _financeService = financeService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        _financeService.DataChanged += OnFinanceDataChanged;
        RefreshBillReminderBadge();
    }

    private void OnFinanceDataChanged(object? sender, EventArgs e)
    {
        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(RefreshBillReminderBadge);
        }
        else
        {
            RefreshBillReminderBadge();
        }
    }

    public void RefreshBillReminderBadge()
    {
        int count = BillReminderPolicy.Evaluate(_financeService.GetBills(), DateTime.Today).TotalDueCount;
        BillReminderBadgeText = count > 99 ? "99+" : count.ToString();
        BillReminderBadgeVisibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetFrame(Frame frame)
    {
        _contentFrame = frame;
        NavigateTo("Dashboard");
    }

    [RelayCommand]
    public void NavigateTo(string pageName)
    {
        if (_contentFrame == null) return;

        Type pageType = pageName switch
        {
            "Transactions" => typeof(TransactionsPage),
            "Accounts" => typeof(AccountsPage),
            "Bills" => typeof(BillsPage),
            "Settings" => typeof(SettingsPage),
            _ => typeof(DashboardPage)
        };

        if (_contentFrame.CurrentSourcePageType != pageType)
        {
            _contentFrame.Navigate(pageType);
        }

        ActivePage = pageName;
    }

    public void NavigateToTransactionsWithSearch(string query)
    {
        PendingSearchQuery = query?.Trim() ?? string.Empty;
        NavigateTo("Transactions");
    }

    [RelayCommand]
    public void ToggleTheme()
    {
        _themeService.ToggleTheme();
    }
}
