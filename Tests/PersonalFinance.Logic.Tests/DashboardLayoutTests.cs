using AtomFinance.WinUI.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class DashboardLayoutTests
{
    [TestMethod]
    public void Compute_WideWithPlentyOfSpace_KeepsPreferredSizes()
    {
        var result = DashboardLayout.Compute(1400, 900, 420, 340, 290);

        Assert.IsFalse(result.IsCompact);
        Assert.AreEqual(420, result.Right);
        Assert.AreEqual(340, result.Balance);
        Assert.AreEqual(290, result.Top);
    }

    [TestMethod]
    public void Compute_WideWhenShrunkThenGrown_ClampsAndRestoresPreferredSizes()
    {
        // At pageW=960, max right = min(560, 960 - 7 - 560) = 393
        // At pageH=600, max top = min(380, 600 - 76 - 7 - 180) = 337
        var shrunk = DashboardLayout.Compute(960, 520, 500, 420, 350);

        Assert.IsFalse(shrunk.IsCompact);
        Assert.AreEqual(393, shrunk.Right);
        Assert.AreEqual(293, shrunk.Balance); // center = 560, max balance = 560 - 7 - 260 = 293
        Assert.AreEqual(257, shrunk.Top);     // 520 - 76 - 7 - 180 = 257

        var grown = DashboardLayout.Compute(1400, 900, 500, 420, 350);

        Assert.IsFalse(grown.IsCompact);
        Assert.AreEqual(500, grown.Right);
        Assert.AreEqual(420, grown.Balance);
        Assert.AreEqual(350, grown.Top);
    }

    [TestMethod]
    [DataRow(959)]
    [DataRow(716)]
    public void Compute_BelowBreakpoint_SwitchesToCompact(double pageWidth)
    {
        var result = DashboardLayout.Compute(pageWidth, 700, 380, 300, 252);

        Assert.IsTrue(result.IsCompact);
        Assert.AreEqual(0, result.Right);
        Assert.IsTrue(result.Balance >= DashboardLayout.BalanceMinWidth);
        Assert.IsTrue(result.Top >= DashboardLayout.TopSectionMinHeight);
        Assert.IsTrue(result.Top <= DashboardLayout.TopSectionMaxHeight);
    }

    [TestMethod]
    public void Compute_AtExactBreakpoint_IsWide()
    {
        var result = DashboardLayout.Compute(960, 800, 380, 300, 252);

        Assert.IsFalse(result.IsCompact);
        Assert.IsTrue(result.Right >= DashboardLayout.RightPanelMinWidth);
    }

    [TestMethod]
    public void Compute_VerySmallDimensions_NeverViolatesMinimums()
    {
        var compactTiny = DashboardLayout.Compute(300, 300, 100, 100, 100);
        Assert.IsTrue(compactTiny.IsCompact);
        Assert.AreEqual(0, compactTiny.Right);
        Assert.AreEqual(DashboardLayout.BalanceMinWidth, compactTiny.Balance);
        Assert.AreEqual(DashboardLayout.TopSectionMinHeight, compactTiny.Top);

        var wideShort = DashboardLayout.Compute(960, 300, 200, 200, 150);
        Assert.IsFalse(wideShort.IsCompact);
        Assert.IsTrue(wideShort.Right >= DashboardLayout.RightPanelMinWidth);
        Assert.IsTrue(wideShort.Balance >= DashboardLayout.BalanceMinWidth);
        Assert.AreEqual(DashboardLayout.TopSectionMinHeight, wideShort.Top);
    }

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(-10, false)]
    [DataRow(559.9, true)]
    [DataRow(480, true)]
    [DataRow(560, false)]
    [DataRow(720, false)]
    public void ShouldStackGauge_ReturnsExpectedResult(double cardWidth, bool expected)
    {
        Assert.AreEqual(expected, DashboardLayout.ShouldStackGauge(cardWidth));
    }
}
