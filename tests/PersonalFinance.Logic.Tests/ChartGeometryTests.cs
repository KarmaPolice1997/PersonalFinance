using AtomFinance.WinUI.Helpers;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class ChartGeometryTests
{
    [Fact]
    public void ComputeWeeklySpline_InvalidDimensionsOrEmpty_ReturnsNull()
    {
        Assert.Null(ChartGeometry.ComputeWeeklySpline([], 300, 120));
        Assert.Null(ChartGeometry.ComputeWeeklySpline([0.5], 0, 120));
        Assert.Null(ChartGeometry.ComputeWeeklySpline([0.5], 300, 0));
    }

    [Fact]
    public void ComputeWeeklySpline_ValidSevenDays_ProducesHorizontalTangentSegments()
    {
        double[] values = [0.0, 0.5, 1.0, 0.25, 0.75, 0.0, 0.5];
        var spline = ChartGeometry.ComputeWeeklySpline(values, 350, 120);

        Assert.NotNull(spline);
        Assert.Equal(118.0, spline.BaselineY, tolerance: 0.001);
        Assert.Equal(7, spline.Points.Count);
        Assert.Equal(6, spline.Segments.Count);

        // Peak (1.0) maps to topPad (14.0); Zero maps to baselineY (118.0)
        Assert.Equal(118.0, spline.Points[0].Y, tolerance: 0.001);
        Assert.Equal(14.0, spline.Points[2].Y, tolerance: 0.001);

        // Each Bezier segment has horizontal tangents at start and end
        for (int i = 0; i < spline.Segments.Count; i++)
        {
            double midX = (spline.Points[i].X + spline.Points[i + 1].X) / 2.0;
            Assert.Equal(midX, spline.Segments[i].Control1.X, tolerance: 0.001);
            Assert.Equal(spline.Points[i].Y, spline.Segments[i].Control1.Y, tolerance: 0.001);
            Assert.Equal(midX, spline.Segments[i].Control2.X, tolerance: 0.001);
            Assert.Equal(spline.Points[i + 1].Y, spline.Segments[i].Control2.Y, tolerance: 0.001);
        }
    }

    [Fact]
    public void ComputeGaugeArcs_HandlesZeroHalfFullAndClamping()
    {
        var zero = ChartGeometry.ComputeGaugeArcs(-10);
        Assert.False(zero.ShowHealthArc);
        Assert.True(zero.ShowTargetArc);
        Assert.Equal(zero.StartLeft, zero.TargetStart);

        var half = ChartGeometry.ComputeGaugeArcs(50);
        Assert.True(half.ShowHealthArc);
        Assert.True(half.ShowTargetArc);
        Assert.Equal(105.0, half.SplitPoint.X, tolerance: 0.01);
        Assert.Equal(25.0, half.SplitPoint.Y, tolerance: 0.01);

        var full = ChartGeometry.ComputeGaugeArcs(150);
        Assert.True(full.ShowHealthArc);
        Assert.False(full.ShowTargetArc);
        Assert.Equal(full.EndRight, full.HealthEnd);
    }
}
