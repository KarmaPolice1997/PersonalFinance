using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using AtomFinance.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace AtomFinance.WinUI.Views.Dashboard;

public sealed partial class WeeklyActivityChartControl : UserControl
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(DashboardViewModel),
            typeof(WeeklyActivityChartControl),
            new PropertyMetadata(null, OnViewModelChanged));

    private DailyActivityItem? _hoveredDay;

    public DashboardViewModel? ViewModel
    {
        get => (DashboardViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public WeeklyActivityChartControl()
    {
        InitializeComponent();
        Loaded += (_, _) => RenderWeeklyChart();
        ActualThemeChanged += (_, _) => RenderWeeklyChart();
        WeeklyPlotArea.SizeChanged += OnWeeklyPlotAreaSizeChanged;
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not WeeklyActivityChartControl control) return;

        if (e.OldValue is DashboardViewModel oldVm)
            oldVm.WeeklyActivityUpdated -= control.OnWeeklyActivityUpdated;

        if (e.NewValue is DashboardViewModel newVm)
            newVm.WeeklyActivityUpdated += control.OnWeeklyActivityUpdated;

        control.Bindings.Update();
        control.RenderWeeklyChart();
    }

    private void OnWeeklyActivityUpdated(object? sender, EventArgs e) => RenderWeeklyChart();

    private void OnWeeklyPlotAreaSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ViewModel?.UpdateChartPlotHeight(e.NewSize.Height);
        RenderWeeklyChart();
    }

    private void OnActivityColumnPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is DailyActivityItem item)
        {
            _hoveredDay = item;
            ViewModel?.SetHoveredDay(item);
            RenderWeeklyChart();
        }
    }

    private void OnActivityColumnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _hoveredDay = null;
        ViewModel?.SetHoveredDay(null);
        RenderWeeklyChart();
    }

    private void RenderWeeklyChart()
    {
        var items = ViewModel?.WeeklyActivities;
        if (items == null || items.Count == 0)
        {
            ClearChart();
            return;
        }

        var spline = ChartGeometry.ComputeWeeklySpline(
            items.Select(i => i.NormalizedValue).ToList(),
            WeeklyPlotArea.ActualWidth,
            WeeklyPlotArea.ActualHeight);

        if (spline == null)
        {
            ClearChart();
            return;
        }

        Point startPt = ToPoint(spline.Points[0]);
        var splineFigure = new PathFigure { StartPoint = startPt, IsClosed = false };
        var areaFigure = new PathFigure
        {
            StartPoint = new Point(startPt.X, spline.BaselineY),
            IsClosed = true
        };
        areaFigure.Segments.Add(new LineSegment { Point = startPt });

        foreach (var seg in spline.Segments)
        {
            var c1 = ToPoint(seg.Control1);
            var c2 = ToPoint(seg.Control2);
            var end = ToPoint(seg.End);

            splineFigure.Segments.Add(new BezierSegment { Point1 = c1, Point2 = c2, Point3 = end });
            areaFigure.Segments.Add(new BezierSegment { Point1 = c1, Point2 = c2, Point3 = end });
        }

        Point lastPt = ToPoint(spline.Points[^1]);
        areaFigure.Segments.Add(new LineSegment { Point = new Point(lastPt.X, spline.BaselineY) });

        var splineGeometry = new PathGeometry();
        splineGeometry.Figures.Add(splineFigure);
        WeeklySplinePath.Data = splineGeometry;

        var areaGeometry = new PathGeometry();
        areaGeometry.Figures.Add(areaFigure);
        WeeklyAreaPath.Data = areaGeometry;

        RenderDots(items, spline.Points);
    }

    private void RenderDots(IReadOnlyList<DailyActivityItem> items, IReadOnlyList<Point2D> points)
    {
        WeeklyDotsCanvas.Children.Clear();
        Brush? lineBrush = ResolveThemeBrush("ChartLineBrush");
        Brush? mintBrush = ResolveThemeBrush("AccentMintBrush");
        Brush? surfaceBrush = ResolveThemeBrush("SurfaceCardBrush");

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            bool isHighlighted = ReferenceEquals(item, _hoveredDay) || (_hoveredDay == null && item.IsToday);
            double dotSize = isHighlighted ? 10.0 : 6.0;

            var dot = new Ellipse
            {
                Width = dotSize,
                Height = dotSize,
                Fill = isHighlighted ? (surfaceBrush ?? lineBrush) : lineBrush,
                Stroke = ReferenceEquals(item, _hoveredDay) || item.IsToday ? (mintBrush ?? lineBrush) : lineBrush,
                StrokeThickness = isHighlighted ? 2.5 : 0
            };

            Canvas.SetLeft(dot, points[i].X - dotSize / 2.0);
            Canvas.SetTop(dot, points[i].Y - dotSize / 2.0);
            WeeklyDotsCanvas.Children.Add(dot);
        }
    }

    private void ClearChart()
    {
        WeeklySplinePath.Data = null;
        WeeklyAreaPath.Data = null;
        WeeklyDotsCanvas.Children.Clear();
    }

    private static Point ToPoint(Point2D pt) => new(pt.X, pt.Y);

    private Brush? ResolveThemeBrush(string key)
    {
        string themeKey = ActualTheme == ElementTheme.Light ? "Light" : "Default";
        foreach (var dict in Application.Current.Resources.MergedDictionaries)
        {
            if (dict.ThemeDictionaries.TryGetValue(themeKey, out object? themeDictObj) &&
                themeDictObj is ResourceDictionary themeDict &&
                themeDict.TryGetValue(key, out object? val) &&
                val is Brush brush)
            {
                return brush;
            }
        }

        return Application.Current.Resources.TryGetValue(key, out object? fallback) && fallback is Brush fb
            ? fb
            : null;
    }
}
