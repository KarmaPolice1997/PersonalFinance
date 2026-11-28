using AtomFinance.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtomFinance.WinUI.Views;

public sealed partial class BillsPage : Page
{
    public BillsViewModel ViewModel { get; }

    public BillsPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        ViewModel = new BillsViewModel(App.FinanceService, App.DialogService);
    }

    private async void OnPayClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            await ViewModel.PayBillAsync(id);
        }
    }

    private async void OnEditClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            await ViewModel.EditBillAsync(id);
        }
    }

    private async void OnDeleteClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            await ViewModel.DeleteBillAsync(id);
        }
    }
}
