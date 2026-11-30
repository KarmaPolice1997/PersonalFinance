using AtomFinance.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtomFinance.WinUI.Views.Dashboard;

public sealed partial class BalanceCardControl : UserControl
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DashboardViewModel),
            typeof(BalanceCardControl),
            new PropertyMetadata(null, OnViewModelChanged));

    public DashboardViewModel? ViewModel
    {
        get => (DashboardViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public BalanceCardControl()
    {
        InitializeComponent();
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is BalanceCardControl control)
            control.Bindings.Update();
    }
}
