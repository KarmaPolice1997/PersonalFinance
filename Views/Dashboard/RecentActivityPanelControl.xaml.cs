using AtomFinance.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace AtomFinance.WinUI.Views.Dashboard;

public sealed partial class RecentActivityPanelControl : UserControl
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DashboardViewModel),
            typeof(RecentActivityPanelControl),
            new PropertyMetadata(null, OnViewModelChanged));

    public DashboardViewModel? ViewModel
    {
        get => (DashboardViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public RecentActivityPanelControl()
    {
        InitializeComponent();
    }

    public void SetCompactScroll(bool isCompact)
    {
        RightPanelScroll.VerticalScrollMode = isCompact ? ScrollMode.Disabled : ScrollMode.Auto;
        RightPanelScroll.VerticalScrollBarVisibility = isCompact ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is RecentActivityPanelControl control)
            control.Bindings.Update();
    }

    private void OnSearchBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            ViewModel?.GoToTransactions();
        }
    }
}
