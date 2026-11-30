using Microsoft.VisualStudio.TestTools.UnitTesting;
using AtomFinance.WinUI.Services;
using PersonalFinance.Tests.Shared;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class BudgetTests
{
    [TestMethod]
    public void GetMonthlyBudget_WhenUnset_ReturnsDefaultFifteenMillion()
    {
        using var testDb = new TestDatabase();

        Assert.AreEqual(15_000_000m, testDb.Service.GetMonthlyBudget());
    }

    [TestMethod]
    public void SetMonthlyBudget_ValidDecimal_PersistsExactValueAndRaisesDataChangedOnce()
    {
        using var testDb = new TestDatabase();
        int eventCount = 0;
        testDb.Service.DataChanged += (_, _) => eventCount++;

        testDb.Service.SetMonthlyBudget(2_500_000.5m);

        Assert.AreEqual(2_500_000.5m, testDb.Service.GetMonthlyBudget());
        Assert.AreEqual(1, eventCount);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-500)]
    public void SetMonthlyBudget_NonPositive_ThrowsArgumentExceptionWithoutRaisingDataChanged(double rawAmount)
    {
        using var testDb = new TestDatabase();
        int eventCount = 0;
        testDb.Service.DataChanged += (_, _) => eventCount++;

        Assert.ThrowsException<ArgumentException>(() => testDb.Service.SetMonthlyBudget((decimal)rawAmount));
        Assert.AreEqual(0, eventCount);
    }

    [TestMethod]
    public void GetMonthlyBudget_PreExistingLegacySetting_ReadsCorrectly()
    {
        using var testDb = new TestDatabase();
        testDb.Service.SetSetting(FinanceService.MonthlyBudgetKey, "15000000");

        Assert.AreEqual(15_000_000m, testDb.Service.GetMonthlyBudget());
    }
}
