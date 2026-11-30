using Microsoft.VisualStudio.TestTools.UnitTesting;
using PersonalFinance.Tests.Shared;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class FinanceServiceTests
{
    [TestMethod]
    public void GetSummary_OnCleanEmptyDatabase_ReturnsAllZeros()
    {
        using var testDb = new TestDatabase();

        var summary = testDb.Service.GetSummary();

        Assert.IsEmpty(testDb.Service.GetAllAccounts());
        Assert.AreEqual(0m, summary.TotalAssets);
        Assert.AreEqual(0m, summary.TotalIncome);
        Assert.AreEqual(0m, summary.TotalExpense);
    }

    [TestMethod]
    public void GetSummary_TotalAssetsEqualsSumOfAccountCurrentBalances()
    {
        using var testDb = new TestDatabase(seedDemoData: true);

        var accounts = testDb.Service.GetAllAccounts();
        var summary = testDb.Service.GetSummary();

        Assert.IsTrue(accounts.Count > 0);
        Assert.IsTrue(summary.TotalAssets > 0m);
        Assert.AreEqual(accounts.Sum(a => a.CurrentBalance), summary.TotalAssets);
    }
}
