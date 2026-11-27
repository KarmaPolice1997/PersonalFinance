using Microsoft.VisualStudio.TestTools.UnitTesting;
using PersonalFinance.Tests.Shared;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class FinanceServiceTests
{
    [TestMethod]
    public void GetSummary_TotalAssetsEqualsSumOfAccountCurrentBalances()
    {
        using var testDb = new TestDatabase();

        var accounts = testDb.Service.GetAllAccounts();
        var summary = testDb.Service.GetSummary();

        Assert.AreEqual(accounts.Sum(a => a.CurrentBalance), summary.TotalAssets);
    }
}
