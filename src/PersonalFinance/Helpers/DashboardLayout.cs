namespace AtomFinance.WinUI.Helpers;

public readonly record struct DashboardLayoutResult(bool IsCompact, double Right, double Balance, double Top);

/// <summary>
/// Pure responsive layout math for the Dashboard page (Wide vs Compact breakpoints and clamped pane sizes).
/// </summary>
public static class DashboardLayout
{
    public const double CompactBreakpoint = 960;
    public const double CenterMinWidth = 560;
    public const double SplitterThickness = 7;
    public const double HeaderHeight = 76;

    public const double RightPanelMinWidth = 280;
    public const double RightPanelMaxWidth = 560;

    public const double BalanceMinWidth = 230;
    public const double BalanceMaxWidth = 440;
    public const double ChartMinWidth = 260;

    public const double TopSectionMinHeight = 210;
    public const double TopSectionMaxHeight = 380;
    public const double BottomSectionMinHeight = 180;

    public const double GaugeStackThreshold = 560;

    public static DashboardLayoutResult Compute(
        double pageW,
        double pageH,
        double prefRight,
        double prefBalance,
        double prefTop)
    {
        bool isCompact = pageW < CompactBreakpoint;

        if (!isCompact)
        {
            double rightMax = Math.Min(RightPanelMaxWidth, pageW - SplitterThickness - CenterMinWidth);
            double right = Math.Clamp(prefRight, RightPanelMinWidth, Math.Max(RightPanelMinWidth, rightMax));

            double center = Math.Max(CenterMinWidth, pageW - SplitterThickness - right);
            double balanceMax = Math.Min(BalanceMaxWidth, center - SplitterThickness - ChartMinWidth);
            double balance = Math.Clamp(prefBalance, BalanceMinWidth, Math.Max(BalanceMinWidth, balanceMax));

            double topMax = Math.Min(TopSectionMaxHeight, pageH - HeaderHeight - SplitterThickness - BottomSectionMinHeight);
            double top = Math.Clamp(prefTop, TopSectionMinHeight, Math.Max(TopSectionMinHeight, topMax));

            return new DashboardLayoutResult(false, right, balance, top);
        }
        else
        {
            double balanceMax = Math.Min(BalanceMaxWidth, Math.Max(BalanceMinWidth, pageW - SplitterThickness - ChartMinWidth));
            double balance = Math.Clamp(prefBalance, BalanceMinWidth, balanceMax);
            double top = Math.Clamp(prefTop, TopSectionMinHeight, TopSectionMaxHeight);

            return new DashboardLayoutResult(true, 0, balance, top);
        }
    }

    public static bool ShouldStackGauge(double cardWidth) =>
        cardWidth > 0 && cardWidth < GaugeStackThreshold;
}
