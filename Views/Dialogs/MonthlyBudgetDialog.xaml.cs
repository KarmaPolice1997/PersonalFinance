using System.Globalization;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtomFinance.WinUI.Views.Dialogs;

public sealed partial class MonthlyBudgetDialog : ContentDialog
{
    private readonly IFinanceService _financeService;

    public decimal SavedAmount { get; private set; }

    public MonthlyBudgetDialog(IFinanceService financeService, decimal currentBudget)
    {
        _financeService = financeService;
        InitializeComponent();
        BudgetBox.Text = currentBudget.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var validation = MonthlyBudgetForm.Validate(BudgetBox.Text);
        if (!validation.IsValid)
        {
            ErrorText.Text = validation.Error;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        try
        {
            _financeService.SetMonthlyBudget(validation.Value);
            SavedAmount = validation.Value;
        }
        catch (Exception ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
        }
    }
}
