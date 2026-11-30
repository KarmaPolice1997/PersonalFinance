using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using AtomFinance.WinUI.Views.Dialogs;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtomFinance.WinUI.Services;

public class DialogService : IDialogService
{
    private readonly IFinanceService _financeService;
    private readonly ThemeService _themeService;
    private readonly DialogGate _dialogGate = new();
    private Window? _window;

    public DialogService(IFinanceService financeService, ThemeService themeService)
    {
        _financeService = financeService;
        _themeService = themeService;
    }

    public void SetWindow(Window window) => _window = window;

    private XamlRoot? CurrentXamlRoot => _window?.Content?.XamlRoot;
    private ElementTheme DialogTheme => _themeService.CurrentTheme;
    private nint WindowHandle => _window != null
        ? WinRT.Interop.WindowNative.GetWindowHandle(_window)
        : nint.Zero;

    // Every dialog must be shown through DialogGate so two never open at once.
    private Task<ContentDialogResult> ConfigureAndShowAsync(ContentDialog dialog)
    {
        dialog.XamlRoot = CurrentXamlRoot;
        dialog.RequestedTheme = DialogTheme;
        return _dialogGate.RunAsync(() => dialog.ShowAsync().AsTask());
    }

    public async Task ShowMessageAsync(string title, string message)
    {
        if (CurrentXamlRoot == null) return;

        var dlg = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "Đóng"
        };
        await ConfigureAndShowAsync(dlg);
    }

    public async Task<bool> ShowConfirmAsync(string title, string message, string confirmText = "Đồng ý", string cancelText = "Hủy")
    {
        if (CurrentXamlRoot == null) return false;

        var dlg = new ContentDialog
        {
            Title = title,
            Content = message,
            PrimaryButtonText = confirmText,
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.Primary
        };
        return await ConfigureAndShowAsync(dlg) == ContentDialogResult.Primary;
    }

    public Task<Transaction?> ShowAddTransactionDialogAsync() =>
        ShowTransactionDialogAsync(null);

    public Task<Transaction?> ShowEditTransactionDialogAsync(Transaction existing) =>
        ShowTransactionDialogAsync(existing);

    private async Task<Transaction?> ShowTransactionDialogAsync(Transaction? existing)
    {
        if (CurrentXamlRoot == null) return null;

        var accounts = _financeService.GetAllAccounts();
        if (accounts.Count == 0)
        {
            await ShowMessageAsync("Chưa có tài khoản", "Vui lòng tạo ít nhất một tài khoản / thẻ trước khi ghi nhận giao dịch.");
            return null;
        }

        var expenseCategories = _financeService.GetAllCategories(TransactionType.Expense);
        var incomeCategories = _financeService.GetAllCategories(TransactionType.Income);

        var dlg = new TransactionDialog(_financeService, accounts, expenseCategories, incomeCategories, existing);
        var result = await ConfigureAndShowAsync(dlg);
        return result == ContentDialogResult.Primary ? dlg.SavedTransaction : null;
    }

    public Task<Account?> ShowAddAccountDialogAsync() =>
        ShowAccountDialogAsync(null);

    public Task<Account?> ShowEditAccountDialogAsync(Account existing) =>
        ShowAccountDialogAsync(existing);

    private async Task<Account?> ShowAccountDialogAsync(Account? existing)
    {
        if (CurrentXamlRoot == null) return null;

        var dlg = new AccountDialog(_financeService, existing);
        var result = await ConfigureAndShowAsync(dlg);
        return result == ContentDialogResult.Primary ? dlg.SavedAccount : null;
    }

    public async Task ShowManageCategoriesDialogAsync()
    {
        if (CurrentXamlRoot == null) return;

        var dlg = new CategoriesDialog(_financeService);
        await ConfigureAndShowAsync(dlg);
    }

    public async Task ShowMonthlyBudgetDialogAsync()
    {
        if (CurrentXamlRoot == null) return;

        var dlg = new MonthlyBudgetDialog(_financeService, _financeService.GetMonthlyBudget());
        var result = await ConfigureAndShowAsync(dlg);
        if (result != ContentDialogResult.Primary || dlg.SavedAmount <= 0m) return;

        await ShowMessageAsync("Đã lưu hạn mức", $"Hạn mức chi tiêu tháng mới là {Formatters.Currency(dlg.SavedAmount)}.");
    }

    public async Task<string?> PickSaveDatabaseFileAsync()
    {
        try
        {
            var savePicker = new Windows.Storage.Pickers.FileSavePicker();
            savePicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
            savePicker.FileTypeChoices.Add("SQLite Database", [".db"]);
            savePicker.SuggestedFileName = $"PersonalFinance_Backup_{DateTime.Now:yyyyMMdd_HHmmss}";

            WinRT.Interop.InitializeWithWindow.Initialize(savePicker, WindowHandle);
            var file = await savePicker.PickSaveFileAsync();
            return file?.Path;
        }
        catch (Exception ex)
        {
            ErrorLog.Log(nameof(PickSaveDatabaseFileAsync), ex);
            throw;
        }
    }

    public async Task<string?> PickOpenDatabaseFileAsync()
    {
        try
        {
            var openPicker = new Windows.Storage.Pickers.FileOpenPicker();
            openPicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
            openPicker.FileTypeFilter.Add(".db");

            WinRT.Interop.InitializeWithWindow.Initialize(openPicker, WindowHandle);
            var file = await openPicker.PickSingleFileAsync();
            return file?.Path;
        }
        catch (Exception ex)
        {
            ErrorLog.Log(nameof(PickOpenDatabaseFileAsync), ex);
            throw;
        }
    }
}
