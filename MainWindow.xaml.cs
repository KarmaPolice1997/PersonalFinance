using System.Runtime.InteropServices;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Velopack;
using Windows.Graphics;

namespace AtomFinance.WinUI;

public sealed partial class MainWindow : Window
{
    private const double BaseMinWidthEpx = 800;
    private const double BaseMinHeightEpx = 600;
    private const double BaseStartWidthEpx = 1360;
    private const double BaseStartHeightEpx = 860;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    private double _lastScale;
    private bool _xamlRootSubscribed;
    private DateTime _lastObservedDate = DateTime.Today;
    private readonly DispatcherQueueTimer _dateCheckTimer;
    private UpdateInfo? _pendingUpdate;

    public ShellViewModel ViewModel => App.ShellViewModel;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        double initialScale = GetInitialScale();
        _lastScale = initialScale;
        ApplyMinimumSize(initialScale);
        ApplyInitialWindowBounds(initialScale);

        if (Content is FrameworkElement rootElement)
        {
            rootElement.Loaded += OnRootLoaded;
        }

        ViewModel.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.ActivePage))
            {
                UpdateNavIndicators(ViewModel.ActivePage);
            }
        };

        NavDashboardBtn.Click += (s, e) => ViewModel.NavigateTo("Dashboard");
        NavTransactionsBtn.Click += (s, e) => ViewModel.NavigateTo("Transactions");
        NavAccountsBtn.Click += (s, e) => ViewModel.NavigateTo("Accounts");
        NavBillsBtn.Click += (s, e) => ViewModel.NavigateTo("Bills");
        NavSettingsBtn.Click += (s, e) => ViewModel.NavigateTo("Settings");
        LogoBtn.Click += (s, e) => ViewModel.NavigateTo("Dashboard");
        ThemeToggleBtn.Click += (s, e) => ViewModel.ToggleTheme();

        // Check every 60s whether the calendar day rolled over while running
        _dateCheckTimer = DispatcherQueue.CreateTimer();
        _dateCheckTimer.Interval = TimeSpan.FromSeconds(60);
        _dateCheckTimer.Tick += OnDateCheckTimerTick;
        _dateCheckTimer.Start();
        Closed += (_, _) => _dateCheckTimer.Stop();

        // Initialize frame in ShellViewModel and navigate to Dashboard
        ViewModel.SetFrame(RootFrame);
        UpdateNavIndicators("Dashboard");
    }

    public void BringToFront()
    {
        if (AppWindow.Presenter is OverlappedPresenter presenter && presenter.State == OverlappedPresenterState.Minimized)
        {
            presenter.Restore();
        }

        Activate();
        nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        if (hwnd != nint.Zero)
        {
            SetForegroundWindow(hwnd);
        }
    }

    public void ShowUpdateAvailable(UpdateInfo update)
    {
        _pendingUpdate = update;
        UpdateInfoBar.Title = $"Có bản cập nhật v{update.TargetFullRelease.Version}";
        UpdateInfoBar.Message = "Phiên bản mới đã sẵn sàng từ GitHub Releases.";
        UpdateInfoBar.Severity = InfoBarSeverity.Informational;
        UpdateInstallBtn.IsEnabled = true;
        UpdateInfoBar.IsOpen = true;
    }

    private async void OnUpdateInstallClicked(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate == null)
            return;

        UpdateInstallBtn.IsEnabled = false;
        UpdateInfoBar.Severity = InfoBarSeverity.Informational;
        UpdateInfoBar.Message = "Đang tải bản cập nhật...";

        try
        {
            await App.UpdateService.DownloadAndApplyAsync(
                _pendingUpdate,
                progress => DispatcherQueue.TryEnqueue(() => UpdateInfoBar.Message = $"Đang tải bản cập nhật... {progress}%"),
                App.ShutdownResources,
                App.ResumeResources);
        }
        catch (Exception ex)
        {
            ErrorLog.Log("MainWindow.OnUpdateInstallClicked", ex);
            UpdateInfoBar.Severity = InfoBarSeverity.Error;
            UpdateInfoBar.Message = $"Không thể tải bản cập nhật: {ex.Message}";
            UpdateInstallBtn.IsEnabled = true;
        }
    }

    private void OnDateCheckTimerTick(DispatcherQueueTimer sender, object args)
    {
        DateTime today = DateTime.Today;
        if (today != _lastObservedDate)
        {
            _lastObservedDate = today;
            App.FinanceService.NotifyDataChanged();
            App.BillNotificationService?.CheckAndShowDueNotifications(today);
        }
    }

    private double GetInitialScale()
    {
        nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        uint dpi = hwnd != nint.Zero ? GetDpiForWindow(hwnd) : 96;
        return dpi > 0 ? dpi / 96.0 : 1.0;
    }

    private void ApplyMinimumSize(double scale)
    {
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)Math.Round(BaseMinWidthEpx * scale);
            presenter.PreferredMinimumHeight = (int)Math.Round(BaseMinHeightEpx * scale);
        }
    }

    private void ApplyInitialWindowBounds(double scale)
    {
        var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        var workArea = displayArea.WorkArea;

        int minW = (int)Math.Round(BaseMinWidthEpx * scale);
        int minH = (int)Math.Round(BaseMinHeightEpx * scale);
        int maxW = Math.Max(minW, (int)Math.Floor(workArea.Width * 0.9));
        int maxH = Math.Max(minH, (int)Math.Floor(workArea.Height * 0.9));

        int startW = Math.Min(Math.Clamp((int)Math.Round(BaseStartWidthEpx * scale), minW, maxW), workArea.Width);
        int startH = Math.Min(Math.Clamp((int)Math.Round(BaseStartHeightEpx * scale), minH, maxH), workArea.Height);

        int startX = workArea.X + Math.Max(0, (workArea.Width - startW) / 2);
        int startY = workArea.Y + Math.Max(0, (workArea.Height - startH) / 2);

        AppWindow.MoveAndResize(new RectInt32(startX, startY, startW, startH));
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        if (_xamlRootSubscribed || sender is not FrameworkElement rootElement || rootElement.XamlRoot == null)
            return;

        _xamlRootSubscribed = true;
        double currentScale = rootElement.XamlRoot.RasterizationScale;
        if (currentScale > 0 && Math.Abs(currentScale - _lastScale) > 0.001)
        {
            _lastScale = currentScale;
            ApplyMinimumSize(currentScale);
        }

        rootElement.XamlRoot.Changed += OnXamlRootChanged;
    }

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        double scale = sender.RasterizationScale;
        if (scale > 0 && Math.Abs(scale - _lastScale) > 0.001)
        {
            _lastScale = scale;
            ApplyMinimumSize(scale);
        }
    }

    private void UpdateNavIndicators(string activePage)
    {
        IndicatorDashboard.Visibility = activePage == "Dashboard" ? Visibility.Visible : Visibility.Collapsed;
        IndicatorTransactions.Visibility = activePage == "Transactions" ? Visibility.Visible : Visibility.Collapsed;
        IndicatorAccounts.Visibility = activePage == "Accounts" ? Visibility.Visible : Visibility.Collapsed;
        IndicatorBills.Visibility = activePage == "Bills" ? Visibility.Visible : Visibility.Collapsed;
        IndicatorSettings.Visibility = activePage == "Settings" ? Visibility.Visible : Visibility.Collapsed;
    }
}
