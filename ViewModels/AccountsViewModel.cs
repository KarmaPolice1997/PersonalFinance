using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using AtomFinance.WinUI.Services;

namespace AtomFinance.WinUI.ViewModels;

public partial class AccountsViewModel : ViewModelBase
{
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    public partial string TotalAssetsText { get; set; } = "0 đ";

    public ObservableCollection<AccountItem> Accounts { get; } = new();

    public AccountsViewModel(IFinanceService financeService, IDialogService dialogService)
        : base(financeService)
    {
        _dialogService = dialogService;
        RefreshAccounts();
    }

    protected override void OnDataRefreshed()
    {
        RefreshAccounts();
    }

    [RelayCommand]
    public async Task AddAccountAsync()
    {
        await _dialogService.ShowAddAccountDialogAsync();
    }

    [RelayCommand]
    public async Task EditAccountAsync(string id)
    {
        try
        {
            var item = Accounts.FirstOrDefault(a => a.Id == id);
            if (item == null) return;

            await _dialogService.ShowEditAccountDialogAsync(item.RawAccount);
        }
        catch (Exception ex)
        {
            ErrorLog.Log("AccountsViewModel.EditAccountAsync", ex);
            await _dialogService.ShowMessageAsync("Lỗi sửa tài khoản", ex.Message);
        }
    }

    [RelayCommand]
    public async Task DeleteAccountAsync(string id)
    {
        try
        {
            bool confirm = await _dialogService.ShowConfirmAsync("Xác nhận xóa", "Bạn có chắc chắn muốn xóa tài khoản này không?");
            if (!confirm) return;

            if (!FinanceService.DeleteAccount(id, out string error))
            {
                await _dialogService.ShowMessageAsync("Không thể xóa", error);
            }
        }
        catch (Exception ex)
        {
            ErrorLog.Log("AccountsViewModel.DeleteAccountAsync", ex);
            await _dialogService.ShowMessageAsync("Lỗi xóa tài khoản", ex.Message);
        }
    }

    public void RefreshAccounts()
    {
        Accounts.Clear();
        var list = FinanceService.GetAllAccounts();

        decimal total = 0;
        foreach (var acc in list)
        {
            total += acc.CurrentBalance;

            string typeName = DisplayHelpers.GetAccountTypeName(acc.Type);

            Accounts.Add(new AccountItem(
                acc.Id,
                acc.Name,
                Formatters.Currency(acc.CurrentBalance, acc.Currency),
                string.IsNullOrWhiteSpace(acc.Description) ? typeName : acc.Description,
                typeName,
                acc,
                EditAccountCommand,
                DeleteAccountCommand
            ));
        }

        TotalAssetsText = $"Tổng tài sản: {Formatters.Currency(total)}";
    }
}
