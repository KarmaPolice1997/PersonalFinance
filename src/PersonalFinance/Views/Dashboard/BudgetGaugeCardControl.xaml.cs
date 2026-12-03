using System.ComponentModel;
using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace AtomFinance.WinUI.Views.Dashboard;

public sealed partial class BudgetGaugeCardControl : UserControl
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DashboardViewModel),
            typeof(BudgetGaugeCardControl),
            new PropertyMetadata(null, OnViewModelChanged));

    public DashboardViewModel? ViewModel
    {
        get => (DashboardViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public BudgetGaugeCardControl()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateGaugeArcs();
        GaugeCardBorder.SizeChanged += OnGaugeCardSizeChanged;
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not BudgetGaugeCardControl control) return;

        if (e.OldValue is DashboardViewModel oldVm)
        {
            oldVm.WeeklyActivityUpdated -= control.OnWeeklyActivityUpdated;
            oldVm.PropertyChanged -= control.OnViewModelPropertyChanged;
        }

        if (e.NewValue is DashboardViewModel newVm)
        {
            newVm.WeeklyActivityUpdated += control.OnWeeklyActivityUpdated;
            newVm.PropertyChanged += control.OnViewModelPropertyChanged;
        }

        control.Bindings.Update();
        control.UpdateGaugeArcs();
    }

    private void OnWeeklyActivityUpdated(object? sender, EventArgs e) => UpdateGaugeArcs();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardViewModel.LimitPercentage))
            UpdateGaugeArcs();
    }

    private void OnGaugeCardSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (DashboardLayout.ShouldStackGauge(e.NewSize.Width))
        {
            Grid.SetColumnSpan(GaugeInfoPanel, 2);
            Grid.SetRow(GaugeVisualContainer, 1);
            Grid.SetColumn(GaugeVisualContainer, 0);
            Grid.SetColumnSpan(GaugeVisualContainer, 2);
            GaugeVisualContainer.Margin = new Thickness(0, 16, 0, 0);
        }
        else
        {
            Grid.SetColumnSpan(GaugeInfoPanel, 1);
            Grid.SetRow(GaugeVisualContainer, 0);
            Grid.SetColumn(GaugeVisualContainer, 1);
            Grid.SetColumnSpan(GaugeVisualContainer, 1);
            GaugeVisualContainer.Margin = new Thickness(32, 0, 0, 0);
        }
    }

    private void UpdateGaugeArcs()
    {
        const double radius = 85.0;
        var arcs = ChartGeometry.ComputeGaugeArcs(ViewModel?.LimitPercentage ?? 0.0, radius: radius);

        GaugeHealthArc.Data = arcs.ShowHealthArc
            ? BuildArcGeometry(arcs.StartLeft, arcs.HealthEnd, radius)
            : null;

        GaugeTargetArc.Data = arcs.ShowTargetArc
            ? BuildArcGeometry(arcs.TargetStart, arcs.EndRight, radius)
            : null;
    }

    private static PathGeometry BuildArcGeometry(Point2D start, Point2D end, double radius)
    {
        var figure = new PathFigure
        {
            StartPoint = new Point(start.X, start.Y),
            IsClosed = false
        };
        figure.Segments.Add(new ArcSegment
        {
            Point = new Point(end.X, end.Y),
            Size = new Size(radius, radius),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = false
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}
