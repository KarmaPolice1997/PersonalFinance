namespace AtomFinance.WinUI.Helpers;

public readonly record struct Point2D(double X, double Y);

public readonly record struct BezierCubic(Point2D Control1, Point2D Control2, Point2D End);

public sealed record SplineData(double BaselineY, IReadOnlyList<Point2D> Points, IReadOnlyList<BezierCubic> Segments);

public sealed record GaugeArcData(
    Point2D StartLeft,
    Point2D EndRight,
    Point2D SplitPoint,
    bool ShowHealthArc,
    Point2D HealthEnd,
    bool ShowTargetArc,
    Point2D TargetStart);

public static class ChartGeometry
{
    public static SplineData? ComputeWeeklySpline(
        IReadOnlyList<double> normalizedValues,
        double width,
        double height,
        double topPad = 14.0)
    {
        if (width <= 0 || height <= 0 || normalizedValues.Count == 0)
            return null;

        double baselineY = Math.Max(topPad + 16.0, height - 2.0);
        double usableHeight = baselineY - topPad;
        int count = normalizedValues.Count;
        double colWidth = width / count;

        var points = new Point2D[count];
        for (int i = 0; i < count; i++)
        {
            double x = (i + 0.5) * colWidth;
            double y = baselineY - (normalizedValues[i] * usableHeight);
            points[i] = new Point2D(x, y);
        }

        // Smooth cubic Bezier spline (horizontal tangents prevent vertical overshoot)
        var segments = new BezierCubic[Math.Max(0, count - 1)];
        for (int i = 0; i < count - 1; i++)
        {
            double midX = (points[i].X + points[i + 1].X) / 2.0;
            segments[i] = new BezierCubic(
                new Point2D(midX, points[i].Y),
                new Point2D(midX, points[i + 1].Y),
                points[i + 1]);
        }

        return new SplineData(baselineY, points, segments);
    }

    public static GaugeArcData ComputeGaugeArcs(
        double limitPercentage,
        double centerX = 105.0,
        double centerY = 110.0,
        double radius = 85.0)
    {
        double ratio = Math.Clamp(limitPercentage / 100.0, 0.0, 1.0);
        double splitAngle = Math.PI * (1.0 - ratio);

        var startLeft = new Point2D(centerX - radius, centerY);
        var endRight = new Point2D(centerX + radius, centerY);
        var splitPoint = new Point2D(
            centerX + radius * Math.Cos(splitAngle),
            centerY - radius * Math.Sin(splitAngle));

        bool showHealth = ratio > 0.005;
        Point2D healthEnd = ratio >= 0.995 ? endRight : splitPoint;

        bool showTarget = ratio < 0.995;
        Point2D targetStart = ratio <= 0.005 ? startLeft : splitPoint;

        return new GaugeArcData(startLeft, endRight, splitPoint, showHealth, healthEnd, showTarget, targetStart);
    }
}
