using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using AtomFinance.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtomFinance.WinUI.Views.Dialogs;

public sealed partial class TransactionDialog : ContentDialog
{
    private readonly IFinanceService _financeService;
    private readonly IReadOnlyList<Account> _accounts;
    private readonly IReadOnlyList<Category> _expenseCategories;
    private readonly IReadOnlyList<Category> _incomeCategories;
    private readonly Transaction? _existing;

    public Transaction? SavedTransaction { get; private set; }

    public TransactionDialog(
        IFinanceService financeService,
        IReadOnlyList<Account> accounts,
        IReadOnlyList<Category> expenseCategories,
        IReadOnlyList<Category> incomeCategories,
        Transaction? existing)
    {
        _financeService = financeService;
        _accounts = accounts;
        _expenseCategories = expenseCategories;
        _incomeCategories = incomeCategories;
        _existing = existing;

        InitializeComponent();

        bool isEdit = existing != null;
        Title = isEdit ? "Sửa giao dịch" : "Thêm giao dịch mới";
        PrimaryButtonText = isEdit ? "Cập nhật" : "Lưu giao dịch";

        TypeCombo.SelectedIndex = existing?.Type switch
        {
            TransactionType.Income => 1,
            TransactionType.Transfer => 2,
            _ => 0
        };
        DatePicker.Date = existing != null ? new DateTimeOffset(existing.TransactionDate) : DateTimeOffset.Now;
        AmountBox.Text = existing != null ? Formatters.InputNumber(existing.Amount) : string.Empty;
        NoteBox.Text = existing?.Note ?? string.Empty;

        PopulateAccounts();
        PopulateCategories(existing?.CategoryId);
        UpdateTransferVisibility();
    }

    private void PopulateAccounts()
    {
        int srcIdx = 0;
        int dstIdx = _accounts.Count > 1 ? 1 : 0;

        for (int i = 0; i < _accounts.Count; i++)
        {
            string name = _accounts[i].Name;
            SourceAccountCombo.Items.Add(name);
            DestAccountCombo.Items.Add(name);

            if (_existing?.SourceAccountId == _accounts[i].Id) srcIdx = i;
            if (_existing?.DestinationAccountId == _accounts[i].Id) dstIdx = i;
        }

        if (_accounts.Count > 0)
        {
            SourceAccountCombo.SelectedIndex = srcIdx;
            DestAccountCombo.SelectedIndex = dstIdx;
        }
    }

    private void PopulateCategories(string? preferredCategoryId = null)
    {
        CategoryCombo.Items.Clear();
        var list = TypeCombo.SelectedIndex == 1 ? _incomeCategories : _expenseCategories;
        int selectedIdx = 0;

        for (int i = 0; i < list.Count; i++)
        {
            CategoryCombo.Items.Add(list[i].Name);
            if (preferredCategoryId != null && list[i].Id == preferredCategoryId)
                selectedIdx = i;
        }

        if (CategoryCombo.Items.Count > 0)
            CategoryCombo.SelectedIndex = selectedIdx;

        CategoryCombo.Visibility = TypeCombo.SelectedIndex == 2 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateTransferVisibility()
    {
        bool isTransfer = TypeCombo.SelectedIndex == 2;
        DestAccountCombo.Visibility = isTransfer ? Visibility.Visible : Visibility.Collapsed;

        bool transferBlocked = isTransfer && _accounts.Count < 2;
        IsPrimaryButtonEnabled = !transferBlocked;
        if (transferBlocked)
        {
            ErrorText.Text = "Cần ít nhất 2 tài khoản khác nhau để thực hiện chuyển khoản.";
            ErrorText.Visibility = Visibility.Visible;
        }
        else
        {
            ErrorText.Visibility = Visibility.Collapsed;
        }
    }

    private void OnTypeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CategoryCombo == null || DestAccountCombo == null)
            return;

        PopulateCategories();
        UpdateTransferVisibility();
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var validation = TransactionForm.Validate(
            TypeCombo.SelectedIndex,
            DatePicker.Date,
            AmountBox.Text,
            SourceAccountCombo.SelectedIndex,
            DestAccountCombo.SelectedIndex,
            CategoryCombo.SelectedIndex,
            _accounts,
            _expenseCategories,
            _incomeCategories,
            NoteBox.Text,
            _existing,
            DateTime.Now);

        if (!validation.IsValid || validation.Value == null)
        {
            ErrorText.Text = validation.Error;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        try
        {
            var res = validation.Value;
            if (res.IsNewTransfer)
            {
                _financeService.TransferFunds(res.FromAccountId!, res.ToAccountId!, res.Amount, res.Date, res.Note);
                SavedTransaction = null;
                return;
            }

            if (_existing != null)
            {
                _financeService.UpdateTransaction(res.Transaction!);
                SavedTransaction = res.Transaction;
                return;
            }

            _financeService.AddTransaction(res.Transaction!);
            SavedTransaction = res.Transaction;
        }
        catch (Exception ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
        }
    }
}
