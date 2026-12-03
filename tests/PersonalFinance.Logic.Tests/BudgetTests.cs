using AtomFinance.WinUI.Services;
using PersonalFinance.Tests.Shared;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class BudgetTests
{
    [Fact]
    public void GetMonthlyBudget_WhenUnset_ReturnsDefaultFifteenMillion()
    {
        using var testDb = new TestDatabase();

        Assert.Equal(15_000_000m, testDb.Service.GetMonthlyBudget());
    }

    [Fact]
    public void SetMonthlyBudget_ValidDecimal_PersistsExactValueAndRaisesDataChangedOnce()
    {
        using var testDb = new TestDatabase();
        int eventCount = 0;
        testDb.Service.DataChanged += (_, _) => eventCount++;

        testDb.Service.SetMonthlyBudget(2_500_000.5m);

        Assert.Equal(2_500_000.5m, testDb.Service.GetMonthlyBudget());
        Assert.Equal(1, eventCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public void SetMonthlyBudget_NonPositive_ThrowsArgumentExceptionWithoutRaisingDataChanged(double rawAmount)
    {
        using var testDb = new TestDatabase();
        int eventCount = 0;
        testDb.Service.DataChanged += (_, _) => eventCount++;

        Assert.Throws<ArgumentException>(() => testDb.Service.SetMonthlyBudget((decimal)rawAmount));
        Assert.Equal(0, eventCount);
    }

    [Fact]
    public void GetMonthlyBudget_PreExistingLegacySetting_ReadsCorrectly()
    {
        using var testDb = new TestDatabase();
        testDb.Service.SetSetting(FinanceService.MonthlyBudgetKey, "15000000");

        Assert.Equal(15_000_000m, testDb.Service.GetMonthlyBudget());
    }
}
