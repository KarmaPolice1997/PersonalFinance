using System.Collections.ObjectModel;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using AtomFinance.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using PersonalFinance.Models;
using PersonalFinance.Services;

namespace AtomFinance.WinUI.ViewModels;

public partial class BillsViewModel : ViewModelBase
{
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    public partial string SummaryText { get; set; } = "Chưa có khoản cần trả nào";

    [ObservableProperty]
    public partial Visibility EmptyStateVisibility { get; set; } = Visibility.Visible;

    [ObservableProperty]
    public partial Visibility ListVisibility { get; set; } = Visibility.Collapsed;

    public ObservableCollection<BillItem> Bills { get; } = new();

    public BillsViewModel(IFinanceService financeService, IDialogService dialogService)
        : base(financeService)
    {
        _dialogService = dialogService;
        RefreshBills();
    }

    protected override void OnDataRefreshed()
    {
        RefreshBills();
    }

    public void RefreshBills()
    {
        Bills.Clear();
        DateTime today = DateTime.Today;
        var allBills = FinanceService.GetBills();

        foreach (var bill in allBills)
        {
            Bills.Add(BillItem.FromBill(bill, today));
        }

        if (allBills.Count == 0)
        {
            SummaryText = "Chưa có khoản cần trả nào";
            EmptyStateVisibility = Visibility.Visible;
            ListVisibility = Visibility.Collapsed;
            return;
        }

        EmptyStateVisibility = Visibility.Collapsed;
        ListVisibility = Visibility.Visible;

        var reminderSummary = BillReminderPolicy.Evaluate(allBills, today);
        var parts = new List<string>();
        if (reminderSummary.OverdueCount > 0) parts.Add($"{reminderSummary.OverdueCount} quá hạn");
        if (reminderSummary.DueTodayCount > 0) parts.Add($"{reminderSummary.DueTodayCount} đến hạn hôm nay");
        if (reminderSummary.DueSoonCount > 0) parts.Add($"{reminderSummary.DueSoonCount} sắp đến hạn");

        int unpaidCount = allBills.Count(b => !b.IsPaid);
        SummaryText = parts.Count > 0
            ? string.Join(" · ", parts)
            : unpaidCount > 0
                ? $"{unpaidCount} khoản chưa đến kỳ nhắc"
                : "Tất cả khoản một lần đã thanh toán";
    }

    [RelayCommand]
    public async Task AddBillAsync()
    {
        try
        {
            await _dialogService.ShowAddBillDialogAsync();
        }
        catch (Exception ex)
        {
            ErrorLog.Log("BillsViewModel.AddBillAsync", ex);
            await _dialogService.ShowMessageAsync("Lỗi thêm khoản cần trả", ex.Message);
        }
    }

    [RelayCommand]
    public async Task EditBillAsync(string id)
    {
        try
        {
            var item = Bills.FirstOrDefault(b => b.Id == id);
            if (item == null) return;

            await _dialogService.ShowEditBillDialogAsync(item.RawBill);
        }
        catch (Exception ex)
        {
            ErrorLog.Log("BillsViewModel.EditBillAsync", ex);
            await _dialogService.ShowMessageAsync("Lỗi sửa khoản cần trả", ex.Message);
        }
    }

    [RelayCommand]
    public async Task PayBillAsync(string id)
    {
        try
        {
            var item = Bills.FirstOrDefault(b => b.Id == id);
            if (item == null) return;

            await _dialogService.ShowPayBillDialogAsync(item.RawBill);
        }
        catch (Exception ex)
        {
            ErrorLog.Log("BillsViewModel.PayBillAsync", ex);
            await _dialogService.ShowMessageAsync("Lỗi thanh toán khoản cần trả", ex.Message);
        }
    }

    [RelayCommand]
    public async Task DeleteBillAsync(string id)
    {
        try
        {
            var item = Bills.FirstOrDefault(b => b.Id == id);
            if (item == null) return;

            bool confirm = await _dialogService.ShowConfirmAsync(
                "Xác nhận xóa",
                $"Bạn có chắc chắn muốn xóa khoản \"{item.Name}\" không?",
                confirmText: "Xóa",
                cancelText: "Hủy");

            if (confirm)
            {
                FinanceService.DeleteBill(id);
            }
        }
        catch (Exception ex)
        {
            ErrorLog.Log("BillsViewModel.DeleteBillAsync", ex);
            await _dialogService.ShowMessageAsync("Lỗi xóa khoản cần trả", ex.Message);
        }
    }
}
