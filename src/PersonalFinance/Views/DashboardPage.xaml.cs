using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;

namespace AtomFinance.WinUI.Views;

public sealed partial class DashboardPage : Page
{
    public DashboardViewModel ViewModel { get; }

    public DashboardPage()
    {
        ViewModel = App.Services.CreateDashboardViewModel();
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        ApplyLayout();

        ViewModel.LayoutResetRequested += (_, _) => ApplyLayout();

        Loaded += (_, _) => ApplyLayout();
        DashboardScroll.SizeChanged += (_, _) => ApplyLayout();
    }

    private void OnMainVerticalSplitterCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
    {
        ViewModel.SaveRightPanelWidth(RightPanelColumn.ActualWidth);
        ApplyLayout();
    }

    private void OnTopRowSplitterCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
    {
        ViewModel.SaveBalanceCardWidth(BalanceColumn.ActualWidth);
        ApplyLayout();
    }

    private void OnCenterHorizontalSplitterCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
    {
        ViewModel.SaveTopSectionHeight(TopSectionRow.ActualHeight);
        ApplyLayout();
    }

    private void OnMainVerticalSplitterDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        ViewModel.SaveRightPanelWidth(DashboardViewModel.DefaultRightPanelWidth);
        ApplyLayout();
    }

    private void OnTopRowSplitterDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        ViewModel.SaveBalanceCardWidth(DashboardViewModel.DefaultBalanceCardWidth);
        ApplyLayout();
    }

    private void OnCenterHorizontalSplitterDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        ViewModel.SaveTopSectionHeight(DashboardViewModel.DefaultTopSectionHeight);
        ApplyLayout();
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

    private void ApplyLayout()
    {
        double pageW = DashboardScroll.ActualWidth;
        double pageH = DashboardScroll.ActualHeight;
        if (pageW <= 0 || pageH <= 0)
        {
            RightPanelColumn.Width = new GridLength(ViewModel.RightPanelWidth, GridUnitType.Pixel);
            BalanceColumn.Width = new GridLength(ViewModel.BalanceCardWidth, GridUnitType.Pixel);
            TopSectionRow.Height = new GridLength(ViewModel.TopSectionHeight, GridUnitType.Pixel);
            return;
        }

        var layout = DashboardLayout.Compute(
            pageW,
            pageH,
            ViewModel.RightPanelWidth,
            ViewModel.BalanceCardWidth,
            ViewModel.TopSectionHeight);

        TopSectionRow.MinHeight = DashboardLayout.TopSectionMinHeight;
        TopSectionRow.MaxHeight = DashboardLayout.TopSectionMaxHeight;
        BottomSectionRow.Height = new GridLength(1, GridUnitType.Star);
        BalanceColumn.MinWidth = DashboardLayout.BalanceMinWidth;
        BalanceColumn.MaxWidth = DashboardLayout.BalanceMaxWidth;
        ChartColumn.Width = new GridLength(1, GridUnitType.Star);

        if (layout.IsCompact)
        {
            DashboardScroll.VerticalScrollMode = ScrollMode.Auto;
            DashboardScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            MainRow.Height = GridLength.Auto;
            CompactRightRow.Height = GridLength.Auto;
            Grid.SetColumnSpan(CenterDashboardGrid, 3);
            MainVerticalSplitter.Visibility = Visibility.Collapsed;
            MainVerticalDividerLine.Visibility = Visibility.Collapsed;

            Grid.SetRow(RightPanelControl, 1);
            Grid.SetColumn(RightPanelControl, 0);
            Grid.SetColumnSpan(RightPanelControl, 3);
            CenterColumn.MinWidth = 0;
            RightPanelColumn.MinWidth = 0;
            RightPanelColumn.MaxWidth = double.PositiveInfinity;
            RightPanelColumn.Width = new GridLength(0, GridUnitType.Pixel);

            RightPanelControl.SetCompactScroll(isCompact: true);
            BottomSectionScroll.VerticalScrollMode = ScrollMode.Disabled;
            BottomSectionScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        }
        else
        {
            DashboardScroll.VerticalScrollMode = ScrollMode.Disabled;
            DashboardScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            MainRow.Height = new GridLength(1, GridUnitType.Star);
            CompactRightRow.Height = new GridLength(0, GridUnitType.Pixel);
            Grid.SetColumnSpan(CenterDashboardGrid, 1);
            MainVerticalSplitter.Visibility = Visibility.Visible;
            MainVerticalDividerLine.Visibility = Visibility.Visible;

            Grid.SetRow(RightPanelControl, 0);
            Grid.SetColumn(RightPanelControl, 2);
            Grid.SetColumnSpan(RightPanelControl, 1);
            CenterColumn.Width = new GridLength(1, GridUnitType.Star);
            CenterColumn.MinWidth = DashboardLayout.CenterMinWidth;
            RightPanelColumn.MinWidth = DashboardLayout.RightPanelMinWidth;
            RightPanelColumn.MaxWidth = DashboardLayout.RightPanelMaxWidth;
            RightPanelColumn.Width = new GridLength(layout.Right, GridUnitType.Pixel);

            RightPanelControl.SetCompactScroll(isCompact: false);
            BottomSectionScroll.VerticalScrollMode = ScrollMode.Auto;
            BottomSectionScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }

        BalanceColumn.Width = new GridLength(layout.Balance, GridUnitType.Pixel);
        TopSectionRow.Height = new GridLength(layout.Top, GridUnitType.Pixel);
    }
}
