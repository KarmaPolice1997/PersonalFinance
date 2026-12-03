using AtomFinance.WinUI.Helpers;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class DashboardLayoutTests
{
    [Fact]
    public void Compute_WideWithPlentyOfSpace_KeepsPreferredSizes()
    {
        var result = DashboardLayout.Compute(1400, 900, 420, 340, 290);

        Assert.False(result.IsCompact);
        Assert.Equal(420, result.Right);
        Assert.Equal(340, result.Balance);
        Assert.Equal(290, result.Top);
    }

    [Fact]
    public void Compute_WideWhenShrunkThenGrown_ClampsAndRestoresPreferredSizes()
    {
        // At pageW=960, max right = min(560, 960 - 7 - 560) = 393
        // At pageH=600, max top = min(380, 600 - 76 - 7 - 180) = 337
        var shrunk = DashboardLayout.Compute(960, 520, 500, 420, 350);

        Assert.False(shrunk.IsCompact);
        Assert.Equal(393, shrunk.Right);
        Assert.Equal(293, shrunk.Balance); // center = 560, max balance = 560 - 7 - 260 = 293
        Assert.Equal(257, shrunk.Top);     // 520 - 76 - 7 - 180 = 257

        var grown = DashboardLayout.Compute(1400, 900, 500, 420, 350);

        Assert.False(grown.IsCompact);
        Assert.Equal(500, grown.Right);
        Assert.Equal(420, grown.Balance);
        Assert.Equal(350, grown.Top);
    }

    [Theory]
    [InlineData(959)]
    [InlineData(716)]
    public void Compute_BelowBreakpoint_SwitchesToCompact(double pageWidth)
    {
        var result = DashboardLayout.Compute(pageWidth, 700, 380, 300, 252);

        Assert.True(result.IsCompact);
        Assert.Equal(0, result.Right);
        Assert.True(result.Balance >= DashboardLayout.BalanceMinWidth);
        Assert.True(result.Top >= DashboardLayout.TopSectionMinHeight);
        Assert.True(result.Top <= DashboardLayout.TopSectionMaxHeight);
    }

    [Fact]
    public void Compute_AtExactBreakpoint_IsWide()
    {
        var result = DashboardLayout.Compute(960, 800, 380, 300, 252);

        Assert.False(result.IsCompact);
        Assert.True(result.Right >= DashboardLayout.RightPanelMinWidth);
    }

    [Fact]
    public void Compute_VerySmallDimensions_NeverViolatesMinimums()
    {
        var compactTiny = DashboardLayout.Compute(300, 300, 100, 100, 100);
        Assert.True(compactTiny.IsCompact);
        Assert.Equal(0, compactTiny.Right);
        Assert.Equal(DashboardLayout.BalanceMinWidth, compactTiny.Balance);
        Assert.Equal(DashboardLayout.TopSectionMinHeight, compactTiny.Top);

        var wideShort = DashboardLayout.Compute(960, 300, 200, 200, 150);
        Assert.False(wideShort.IsCompact);
        Assert.True(wideShort.Right >= DashboardLayout.RightPanelMinWidth);
        Assert.True(wideShort.Balance >= DashboardLayout.BalanceMinWidth);
        Assert.Equal(DashboardLayout.TopSectionMinHeight, wideShort.Top);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(-10, false)]
    [InlineData(559.9, true)]
    [InlineData(480, true)]
    [InlineData(560, false)]
    [InlineData(720, false)]
    public void ShouldStackGauge_ReturnsExpectedResult(double cardWidth, bool expected)
    {
        Assert.Equal(expected, DashboardLayout.ShouldStackGauge(cardWidth));
    }
}
