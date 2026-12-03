using System.Runtime.InteropServices;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Services;
using Microsoft.UI.Xaml;

namespace AtomFinance.WinUI;

public partial class App : Application
{
    private const uint MB_OK = 0x00000000;
    private const uint MB_ICONERROR = 0x00000010;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBoxW(nint hWnd, string lpText, string lpCaption, uint uType);

    private Window? _window;
    private int _isShowingUnhandledDialog;

    public static AppServices Services { get; private set; } = null!;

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
            Services = new AppServices();
        }
        catch (Exception ex)
        {
            ErrorLog.Log("Startup", ex);
            string dbPath = Path.Combine(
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

        _window = new MainWindow(Services);
        _window.Closed += (_, _) => Services.ShutdownResources();
        Services.AttachWindow(_window);
        _window.Activate();

        _ = CheckForUpdatesOnStartupAsync();
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
        if (!Services.UpdateService.IsInstalled)
            return;

        try
        {
            var update = await Services.UpdateService.CheckForUpdatesAsync();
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

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        ErrorLog.Log("UnhandledException", e.Exception);
        e.Handled = true;

        var dispatcher = _window?.DispatcherQueue;
        if (dispatcher == null || Services == null)
            return;

        if (Interlocked.CompareExchange(ref _isShowingUnhandledDialog, 1, 0) != 0)
            return;

        dispatcher.TryEnqueue(async () =>
        {
            try
            {
                await Services.DialogService.ShowMessageAsync(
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
