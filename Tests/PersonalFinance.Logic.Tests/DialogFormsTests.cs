using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class DialogFormsTests
{
    private static readonly Account CashAcc = new() { Id = "acc_cash", Name = "Tiền mặt" };
    private static readonly Account BankAcc = new() { Id = "acc_bank", Name = "Ngân hàng" };
    private static readonly Category FoodCat = new() { Id = "cat_food", Name = "Ăn uống", Type = TransactionType.Expense };
    private static readonly Category SalaryCat = new() { Id = "cat_salary", Name = "Lương", Type = TransactionType.Income };

    [TestMethod]
    [DataRow("0")]
    [DataRow("-50000")]
    [DataRow("abc")]
    [DataRow("")]
    public void TransactionForm_InvalidAmount_Fails(string rawAmount)
    {
        var result = TransactionForm.Validate(
            0, DateTimeOffset.Now, rawAmount, 0, 1, 0,
            [CashAcc, BankAcc], [FoodCat], [SalaryCat], "note", null, DateTime.Now);

        Assert.IsFalse(result.IsValid);
        Assert.IsFalse(string.IsNullOrEmpty(result.Error));
    }

    [TestMethod]
    public void TransactionForm_TransferWithOneAccount_Fails()
    {
        var result = TransactionForm.Validate(
            2, DateTimeOffset.Now, "100,000", 0, 0, 0,
            [CashAcc], [FoodCat], [SalaryCat], "", null, DateTime.Now);

        Assert.IsFalse(result.IsValid);
    }

    [TestMethod]
    public void TransactionForm_TransferWithSameAccount_Fails()
    {
        var result = TransactionForm.Validate(
            2, DateTimeOffset.Now, "100,000", 0, 0, 0,
            [CashAcc, BankAcc], [FoodCat], [SalaryCat], "", null, DateTime.Now);

        Assert.IsFalse(result.IsValid);
    }

    [TestMethod]
    public void TransactionForm_EditOnSameCalendarDate_PreservesOriginalTime()
    {
        var existing = new Transaction
        {
            Id = "tx_1",
            TransactionDate = new DateTime(2026, 11, 20, 14, 35, 10),
            CreatedAt = new DateTime(2026, 11, 20, 14, 35, 10),
            Amount = 50_000m,
            Type = TransactionType.Expense,
            SourceAccountId = CashAcc.Id,
            CategoryId = FoodCat.Id
        };

        var result = TransactionForm.Validate(
            0, new DateTimeOffset(new DateTime(2026, 11, 20)), "75,000", 0, 1, 0,
            [CashAcc, BankAcc], [FoodCat], [SalaryCat], "Cà phê", existing, new DateTime(2026, 11, 30, 9, 0, 0));

        Assert.IsTrue(result.IsValid);
        Assert.IsNotNull(result.Value?.Transaction);
        Assert.AreEqual(existing.TransactionDate, result.Value.Transaction.TransactionDate);
        Assert.AreEqual(75_000m, result.Value.Transaction.Amount);
        Assert.AreEqual("Cà phê", result.Value.Transaction.Note);
    }

    [TestMethod]
    public void AccountForm_BlankNameOrBadBalance_Fails()
    {
        var blank = AccountForm.Validate("   ", 0, "1000", "", null);
        var badBal = AccountForm.Validate("Ví", 0, "not-a-number", "", null);

        Assert.IsFalse(blank.IsValid);
        Assert.IsFalse(badBal.IsValid);
    }

    [TestMethod]
    public void AccountForm_ValidInput_PreservesTypeAndTrimmedFields()
    {
        var result = AccountForm.Validate("  MB Bank  ", 1, "2,500,000", "  Lương  ", null);

        Assert.IsTrue(result.IsValid);
        Assert.AreEqual("MB Bank", result.Value!.Name);
        Assert.AreEqual(AccountType.Bank, result.Value.Type);
        Assert.AreEqual(2_500_000m, result.Value.InitialBalance);
        Assert.AreEqual("Lương", result.Value.Description);
    }

    [TestMethod]
    public void CategoryForm_ValidateNew_HandlesBlankAndValidNames()
    {
        Assert.IsFalse(CategoryForm.ValidateNew("", 0).IsValid);

        var income = CategoryForm.ValidateNew("  Thưởng  ", 1);
        Assert.IsTrue(income.IsValid);
        Assert.AreEqual("Thưởng", income.Value!.Name);
        Assert.AreEqual(TransactionType.Income, income.Value.Type);
    }

    [TestMethod]
    public void MonthlyBudgetForm_ValidAndInvalidValues()
    {
        Assert.IsFalse(MonthlyBudgetForm.Validate("0").IsValid);
        Assert.IsFalse(MonthlyBudgetForm.Validate("-100").IsValid);
        Assert.IsFalse(MonthlyBudgetForm.Validate("abc").IsValid);

        var ok = MonthlyBudgetForm.Validate("15,000,000");
        Assert.IsTrue(ok.IsValid);
        Assert.AreEqual(15_000_000m, ok.Value);
    }
}
