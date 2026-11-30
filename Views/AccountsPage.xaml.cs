using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using AtomFinance.WinUI.ViewModels;

namespace AtomFinance.WinUI.Views;

public sealed partial class AccountsPage : Page
{
    public AccountsViewModel ViewModel { get; }

    public AccountsPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        ViewModel = App.Services.CreateAccountsViewModel();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.SetActive(true);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.SetActive(false);
    }
}
