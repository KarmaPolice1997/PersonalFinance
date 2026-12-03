using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using AtomFinance.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtomFinance.WinUI.Views.Dialogs;

public sealed class CategoryRow
{
    public string Id { get; }
    public string Name { get; }
    public Visibility IncomeVisibility { get; }
    public Visibility ExpenseVisibility { get; }

    public CategoryRow(Category category)
    {
        Id = category.Id;
        Name = category.Name;
        bool isIncome = category.Type == TransactionType.Income;
        IncomeVisibility = isIncome ? Visibility.Visible : Visibility.Collapsed;
        ExpenseVisibility = isIncome ? Visibility.Collapsed : Visibility.Visible;
    }
}

public sealed partial class CategoriesDialog : ContentDialog
{
    private readonly IFinanceService _financeService;

    public CategoriesDialog(IFinanceService financeService)
    {
        _financeService = financeService;
        InitializeComponent();
        RefreshCategories();
    }

    private void RefreshCategories()
    {
        CategoryList.ItemsSource = _financeService
            .GetAllCategories()
            .Select(c => new CategoryRow(c))
            .ToList();
    }

    private void OnAddCategoryClicked(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var validation = CategoryForm.ValidateNew(NameBox.Text, TypeCombo.SelectedIndex);
        if (!validation.IsValid || validation.Value == null)
        {
            ErrorText.Text = validation.Error;
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            _financeService.CreateCategory(validation.Value);
            NameBox.Text = string.Empty;
            RefreshCategories();
        }
        catch (Exception ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    private void OnDeleteCategoryClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string id)
            return;

        ErrorText.Visibility = Visibility.Collapsed;
        if (_financeService.DeleteCategory(id, out string err))
        {
            RefreshCategories();
        }
        else
        {
            ErrorText.Text = err;
            ErrorText.Visibility = Visibility.Visible;
        }
    }
}
