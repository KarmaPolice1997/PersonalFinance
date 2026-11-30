using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using AtomFinance.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtomFinance.WinUI.Views.Dialogs;

public sealed partial class AccountDialog : ContentDialog
{
    private readonly IFinanceService _financeService;
    private readonly Account? _existing;

    public Account? SavedAccount { get; private set; }

    public AccountDialog(IFinanceService financeService, Account? existing)
    {
        _financeService = financeService;
        _existing = existing;

        InitializeComponent();

        bool isEdit = existing != null;
        Title = isEdit ? "Sửa tài khoản / ví" : "Thêm ví / thẻ mới";
        PrimaryButtonText = isEdit ? "Cập nhật" : "Tạo tài khoản";

        NameBox.Text = existing?.Name ?? string.Empty;
        TypeCombo.SelectedIndex = existing != null ? Math.Clamp((int)existing.Type, 0, 4) : 0;
        BalanceBox.Text = existing != null ? Formatters.InputNumber(existing.InitialBalance) : string.Empty;
        DescriptionBox.Text = existing?.Description ?? string.Empty;
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var validation = AccountForm.Validate(
            NameBox.Text,
            TypeCombo.SelectedIndex,
            BalanceBox.Text,
            DescriptionBox.Text,
            _existing);

        if (!validation.IsValid || validation.Value == null)
        {
            ErrorText.Text = validation.Error;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        try
        {
            if (_existing != null)
                _financeService.UpdateAccount(validation.Value);
            else
                _financeService.CreateAccount(validation.Value);

            SavedAccount = validation.Value;
        }
        catch (Exception ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
        }
    }
}
