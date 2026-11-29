using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using PersonalFinance.Data;
using PersonalFinance.Services;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Services;
using AtomFinance.WinUI.ViewModels;

namespace AtomFinance.WinUI;

public partial class App : Application
{
    private const uint MB_OK = 0x00000000;
    private const uint MB_ICONERROR = 0x00000010;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBoxW(nint hWnd, string lpText, string lpCaption, uint uType);

    private Window? _window;
    private static SqliteDatabase? _sqliteDatabase;
    private static int _resourcesShutDown;
    private int _isShowingUnhandledDialog;

    public static Window? MainWindowInstance => ((App)Current)._window;
    public static IFinanceService FinanceService { get; private set; } = null!;
    public static ThemeService ThemeService { get; private set; } = null!;
    public static IDialogService DialogService { get; private set; } = null!;
    public static ShellViewModel ShellViewModel { get; private set; } = null!;
    public static BillNotificationService? BillNotificationService { get; private set; }
    public static UpdateService UpdateService { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            _sqliteDatabase = new SqliteDatabase();
            FinanceService = new FinanceService(_sqliteDatabase);
            ThemeService = new ThemeService(FinanceService);
            DialogService = new DialogService(FinanceService);
            ShellViewModel = new ShellViewModel(ThemeService, FinanceService);
            UpdateService = new UpdateService();
        }
        catch (Exception ex)
        {
            ErrorLog.Log("Startup", ex);
            string dbPath = _sqliteDatabase?.DatabasePath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AtomFinance",
                "personal_finance.db");

            MessageBoxW(
                nint.Zero,
                $"Không thể khởi tạo cơ sở dữ liệu ứng dụng:\n{ex.Message}\n\nĐường dẫn CSDL:\n{dbPath}",
                "Atom Finance — Lỗi khởi động",
                MB_OK | MB_ICONERROR);
            Exit();
            return;
        }

        BillNotificationService = new BillNotificationService(FinanceService);
        BillNotificationService.NotificationClicked += OnBillNotificationClicked;
        BillNotificationService.Register();

        bool launchedFromNotification = false;
        try
        {
            var activatedArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
            launchedFromNotification = activatedArgs.Kind == ExtendedActivationKind.AppNotification;
        }
        catch (Exception ex)
        {
            ErrorLog.Log("App.GetActivatedEventArgs", ex);
        }

        _window = new MainWindow();
        _window.Closed += (s, e) => ShutdownResources();
        ThemeService.Initialize(_window);
        _window.Activate();

        if (launchedFromNotification)
        {
            ShellViewModel.NavigateTo("Bills");
        }

        BillNotificationService.CheckAndShowDueNotifications();
        _ = CheckForUpdatesOnStartupAsync();
    }

    public static void ShutdownResources()
    {
        if (Interlocked.Exchange(ref _resourcesShutDown, 1) != 0)
            return;

        BillNotificationService?.Unregister();
        _sqliteDatabase?.Dispose();
    }

    /// <summary>
    /// Undoes <see cref="ShutdownResources"/> when an update restart fails and the app keeps running.
    /// The database reopens by itself on its next query.
    /// </summary>
    public static void ResumeResources()
    {
        if (Interlocked.Exchange(ref _resourcesShutDown, 0) == 0)
            return;

        BillNotificationService?.Register();
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
        if (!UpdateService.IsInstalled)
            return;

        try
        {
            var update = await UpdateService.CheckForUpdatesAsync();
            if (update == null)
                return;

            var dispatcher = _window?.DispatcherQueue;
            if (dispatcher == null)
                return;

            dispatcher.TryEnqueue(() =>
            {
                if (_window is MainWindow mainWindow)
                {
                    mainWindow.ShowUpdateAvailable(update);
                }
            });
        }
        catch (Exception ex)
        {
            ErrorLog.Log("App.CheckForUpdatesOnStartupAsync", ex);
        }
    }

    private void OnBillNotificationClicked(object? sender, EventArgs e)
    {
        var dispatcher = _window?.DispatcherQueue;
        if (dispatcher == null)
            return;

        dispatcher.TryEnqueue(() =>
        {
            ShellViewModel.NavigateTo("Bills");
            if (_window is MainWindow mainWindow)
            {
                mainWindow.BringToFront();
            }
        });
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        ErrorLog.Log("UnhandledException", e.Exception);
        e.Handled = true;

        var dispatcher = _window?.DispatcherQueue;
        if (dispatcher == null || DialogService == null)
            return;

        if (Interlocked.CompareExchange(ref _isShowingUnhandledDialog, 1, 0) != 0)
            return;

        dispatcher.TryEnqueue(async () =>
        {
            try
            {
                await DialogService.ShowMessageAsync(
                    "Đã xảy ra lỗi không mong muốn",
                    $"{e.Exception.Message}\n\nChi tiết lỗi đã được ghi lại tại:\n{ErrorLog.LogFilePath}");
            }
            catch
            {
                // Ignore secondary failures while displaying error dialog
            }
            finally
            {
                Interlocked.Exchange(ref _isShowingUnhandledDialog, 0);
            }
        });
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        ErrorLog.Log("UnobservedTaskException", e.Exception);
        e.SetObserved();
    }
}
