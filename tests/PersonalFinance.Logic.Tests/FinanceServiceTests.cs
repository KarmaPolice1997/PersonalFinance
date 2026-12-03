using PersonalFinance.Tests.Shared;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class FinanceServiceTests
{
    [Fact]
    public void GetSummary_OnCleanEmptyDatabase_ReturnsAllZeros()
    {
        using var testDb = new TestDatabase();

        var summary = testDb.Service.GetSummary();

        Assert.Empty(testDb.Service.GetAllAccounts());
        Assert.Equal(0m, summary.TotalAssets);
        Assert.Equal(0m, summary.TotalIncome);
        Assert.Equal(0m, summary.TotalExpense);
    }

    [Fact]
    public void GetSummary_TotalAssetsEqualsSumOfAccountCurrentBalances()
    {
        using var testDb = new TestDatabase(seedDemoData: true);

        var accounts = testDb.Service.GetAllAccounts();
        var summary = testDb.Service.GetSummary();

        Assert.True(accounts.Count > 0);
        Assert.True(summary.TotalAssets > 0m);
        Assert.Equal(accounts.Sum(a => a.CurrentBalance), summary.TotalAssets);
    }
}
