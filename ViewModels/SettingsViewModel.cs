using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Services;
using PersonalFinance.Services;

namespace AtomFinance.WinUI.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly IFinanceService _financeService;
    private readonly IDialogService _dialogService;
    private readonly ThemeService _themeService;
    private readonly BillNotificationService? _billNotificationService;
    private readonly UpdateService? _updateService;
    private readonly DispatcherQueue? _dispatcherQueue;

    [ObservableProperty]
    public partial string DatabasePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SelectedThemeIndex { get; set; } = 0;

    [ObservableProperty]
    public partial bool WindowsBillNotificationsEnabled { get; set; } = true;

    [ObservableProperty]
    public partial Visibility WindowsNotificationsDisabledNoteVisibility { get; set; } = Visibility.Collapsed;

    [ObservableProperty]
    public partial string AppVersionText { get; set; } = "Atom Finance v2.0.0 (MVVM & WinUI 3 Native)";

    [ObservableProperty]
    public partial string UpdateStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Visibility UpdateStatusVisibility { get; set; } = Visibility.Collapsed;

    [ObservableProperty]
    public partial bool IsCheckingUpdate { get; set; } = false;

    public SettingsViewModel(
        IFinanceService financeService,
        IDialogService dialogService,
        ThemeService themeService,
        BillNotificationService? billNotificationService = null,
        UpdateService? updateService = null)
    {
        _financeService = financeService;
        _dialogService = dialogService;
        _themeService = themeService;
        _billNotificationService = billNotificationService;
        _updateService = updateService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        DatabasePath = _financeService.DatabasePath;
        AppVersionText = $"Atom Finance v{_updateService?.CurrentVersionText ?? "2.0.0"} (MVVM & WinUI 3 Native)";

        if (_billNotificationService != null)
        {
            WindowsBillNotificationsEnabled = _billNotificationService.IsEnabled;
            WindowsNotificationsDisabledNoteVisibility = (!_billNotificationService.IsRegistered || _billNotificationService.IsDisabledByWindows)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        else
        {
            WindowsNotificationsDisabledNoteVisibility = Visibility.Visible;
        }

        SelectedThemeIndex = _themeService.CurrentTheme switch
        {
            ElementTheme.Light => 1,
            ElementTheme.Dark => 2,
            _ => 0
        };

        _themeService.ThemeChanged += (s, theme) =>
        {
            SelectedThemeIndex = theme switch
            {
                ElementTheme.Light => 1,
                ElementTheme.Dark => 2,
                _ => 0
            };
        };
    }

    partial void OnSelectedThemeIndexChanged(int value)
    {
        var theme = value switch
        {
            1 => ElementTheme.Light,
            2 => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        if (_themeService.CurrentTheme != theme)
        {
            _themeService.SetTheme(theme);
        }
    }

    partial void OnWindowsBillNotificationsEnabledChanged(bool value)
    {
        if (_billNotificationService != null && _billNotificationService.IsEnabled != value)
        {
            _billNotificationService.IsEnabled = value;
        }
    }

    [RelayCommand]
    public async Task BackupAsync()
    {
        var targetPath = await _dialogService.PickSaveDatabaseFileAsync();
        if (string.IsNullOrWhiteSpace(targetPath)) return;

        try
        {
            _financeService.BackupDatabase(targetPath);
            await _dialogService.ShowMessageAsync("Sao lưu thành công", $"Dữ liệu đã được sao lưu an toàn tại:\n{targetPath}");
        }
        catch (Exception ex)
        {
            await _dialogService.ShowMessageAsync("Lỗi sao lưu", ex.Message);
        }
    }

    [RelayCommand]
    public async Task RestoreAsync()
    {
        var sourcePath = await _dialogService.PickOpenDatabaseFileAsync();
        if (string.IsNullOrWhiteSpace(sourcePath)) return;

        bool confirm = await _dialogService.ShowConfirmAsync(
            "Xác nhận phục hồi",
            $"Bạn có chắc chắn muốn thay thế toàn bộ dữ liệu hiện tại bằng file sao lưu này?\n\n{sourcePath}",
            confirmText: "Phục hồi ngay",
            cancelText: "Hủy"
        );

        if (!confirm) return;

        try
        {
            _financeService.RestoreDatabase(sourcePath);
            await _dialogService.ShowMessageAsync("Phục hồi thành công", "Toàn bộ dữ liệu đã được phục hồi thành công.");
        }
        catch (Exception ex)
        {
            await _dialogService.ShowMessageAsync("Lỗi phục hồi", ex.Message);
        }
    }

    [RelayCommand]
    public async Task CheckForUpdatesAsync()
    {
        if (IsCheckingUpdate)
            return;

        if (_updateService == null || !_updateService.IsInstalled)
        {
            UpdateStatusText = "Ứng dụng đang chạy ở chế độ phát triển (chưa cài đặt qua trình cài đặt Velopack).";
            UpdateStatusVisibility = Visibility.Visible;
            return;
        }

        IsCheckingUpdate = true;
        UpdateStatusText = "Đang kiểm tra bản cập nhật trên GitHub...";
        UpdateStatusVisibility = Visibility.Visible;

        try
        {
            var update = await _updateService.CheckForUpdatesAsync();
            if (update == null)
            {
                UpdateStatusText = $"Bạn đang dùng phiên bản mới nhất (v{_updateService.CurrentVersionText}).";
                return;
            }

            bool confirm = await _dialogService.ShowConfirmAsync(
                "Có bản cập nhật mới",
                $"Phiên bản {update.TargetFullRelease.Version} đã sẵn sàng. Bạn có muốn tải về và khởi động lại ứng dụng ngay không?",
                confirmText: "Cập nhật ngay",
                cancelText: "Để sau");

            if (!confirm)
            {
                UpdateStatusText = $"Có bản cập nhật mới: v{update.TargetFullRelease.Version}.";
                return;
            }

            UpdateStatusText = $"Đang tải phiên bản {update.TargetFullRelease.Version}...";
            await _updateService.DownloadAndApplyAsync(update, progress =>
            {
                string msg = $"Đang tải phiên bản {update.TargetFullRelease.Version}... {progress}%";
                if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
                {
                    _dispatcherQueue.TryEnqueue(() => UpdateStatusText = msg);
                }
                else
                {
                    UpdateStatusText = msg;
                }
            }, App.ShutdownResources, App.ResumeResources);
        }
        catch (Exception ex)
        {
            ErrorLog.Log("SettingsViewModel.CheckForUpdatesAsync", ex);
            UpdateStatusText = $"Không thể kiểm tra cập nhật: {ex.Message}";
        }
        finally
        {
            IsCheckingUpdate = false;
        }
    }
}
