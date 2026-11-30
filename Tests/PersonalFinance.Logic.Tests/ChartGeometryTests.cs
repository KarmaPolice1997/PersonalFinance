using AtomFinance.WinUI.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class ChartGeometryTests
{
    [TestMethod]
    public void ComputeWeeklySpline_InvalidDimensionsOrEmpty_ReturnsNull()
    {
        Assert.IsNull(ChartGeometry.ComputeWeeklySpline([], 300, 120));
        Assert.IsNull(ChartGeometry.ComputeWeeklySpline([0.5], 0, 120));
        Assert.IsNull(ChartGeometry.ComputeWeeklySpline([0.5], 300, 0));
    }

    [TestMethod]
    public void ComputeWeeklySpline_ValidSevenDays_ProducesHorizontalTangentSegments()
    {
        double[] values = [0.0, 0.5, 1.0, 0.25, 0.75, 0.0, 0.5];
        var spline = ChartGeometry.ComputeWeeklySpline(values, 350, 120);

        Assert.IsNotNull(spline);
        Assert.AreEqual(118.0, spline.BaselineY, 0.001);
        Assert.AreEqual(7, spline.Points.Count);
        Assert.AreEqual(6, spline.Segments.Count);

        // Peak (1.0) maps to topPad (14.0); Zero maps to baselineY (118.0)
        Assert.AreEqual(118.0, spline.Points[0].Y, 0.001);
        Assert.AreEqual(14.0, spline.Points[2].Y, 0.001);

        // Each Bezier segment has horizontal tangents at start and end
        for (int i = 0; i < spline.Segments.Count; i++)
        {
            double midX = (spline.Points[i].X + spline.Points[i + 1].X) / 2.0;
            Assert.AreEqual(midX, spline.Segments[i].Control1.X, 0.001);
            Assert.AreEqual(spline.Points[i].Y, spline.Segments[i].Control1.Y, 0.001);
            Assert.AreEqual(midX, spline.Segments[i].Control2.X, 0.001);
            Assert.AreEqual(spline.Points[i + 1].Y, spline.Segments[i].Control2.Y, 0.001);
        }
    }

    [TestMethod]
    public void ComputeGaugeArcs_HandlesZeroHalfFullAndClamping()
    {
        var zero = ChartGeometry.ComputeGaugeArcs(-10);
        Assert.IsFalse(zero.ShowHealthArc);
        Assert.IsTrue(zero.ShowTargetArc);
        Assert.AreEqual(zero.StartLeft, zero.TargetStart);

        var half = ChartGeometry.ComputeGaugeArcs(50);
        Assert.IsTrue(half.ShowHealthArc);
        Assert.IsTrue(half.ShowTargetArc);
        Assert.AreEqual(105.0, half.SplitPoint.X, 0.01);
        Assert.AreEqual(25.0, half.SplitPoint.Y, 0.01);

        var full = ChartGeometry.ComputeGaugeArcs(150);
        Assert.IsTrue(full.ShowHealthArc);
        Assert.IsFalse(full.ShowTargetArc);
        Assert.AreEqual(full.EndRight, full.HealthEnd);
    }
}
