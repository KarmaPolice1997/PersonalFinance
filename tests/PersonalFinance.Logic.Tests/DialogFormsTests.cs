using AtomFinance.WinUI.Helpers;
using AtomFinance.WinUI.Models;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class DialogFormsTests
{
    private static readonly Account CashAcc = new() { Id = "acc_cash", Name = "Tiền mặt" };
    private static readonly Account BankAcc = new() { Id = "acc_bank", Name = "Ngân hàng" };
    private static readonly Category FoodCat = new() { Id = "cat_food", Name = "Ăn uống", Type = TransactionType.Expense };
    private static readonly Category SalaryCat = new() { Id = "cat_salary", Name = "Lương", Type = TransactionType.Income };

    [Theory]
    [InlineData("0")]
    [InlineData("-50000")]
    [InlineData("abc")]
    [InlineData("")]
    public void TransactionForm_InvalidAmount_Fails(string rawAmount)
    {
        var result = TransactionForm.Validate(
            0, DateTimeOffset.Now, rawAmount, 0, 1, 0,
            [CashAcc, BankAcc], [FoodCat], [SalaryCat], "note", null, DateTime.Now);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrEmpty(result.Error));
    }

    [Fact]
    public void TransactionForm_TransferWithOneAccount_Fails()
    {
        var result = TransactionForm.Validate(
            2, DateTimeOffset.Now, "100,000", 0, 0, 0,
            [CashAcc], [FoodCat], [SalaryCat], "", null, DateTime.Now);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void TransactionForm_TransferWithSameAccount_Fails()
    {
        var result = TransactionForm.Validate(
            2, DateTimeOffset.Now, "100,000", 0, 0, 0,
            [CashAcc, BankAcc], [FoodCat], [SalaryCat], "", null, DateTime.Now);

        Assert.False(result.IsValid);
    }

    [Fact]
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

        Assert.True(result.IsValid);
        Assert.NotNull(result.Value?.Transaction);
        Assert.Equal(existing.TransactionDate, result.Value.Transaction.TransactionDate);
        Assert.Equal(75_000m, result.Value.Transaction.Amount);
        Assert.Equal("Cà phê", result.Value.Transaction.Note);
    }

    [Fact]
    public void AccountForm_BlankNameOrBadBalance_Fails()
    {
        var blank = AccountForm.Validate("   ", 0, "1000", "", null);
        var badBal = AccountForm.Validate("Ví", 0, "not-a-number", "", null);

        Assert.False(blank.IsValid);
        Assert.False(badBal.IsValid);
    }

    [Fact]
    public void AccountForm_ValidInput_PreservesTypeAndTrimmedFields()
    {
        var result = AccountForm.Validate("  MB Bank  ", 1, "2,500,000", "  Lương  ", null);

        Assert.True(result.IsValid);
        Assert.Equal("MB Bank", result.Value!.Name);
        Assert.Equal(AccountType.Bank, result.Value.Type);
        Assert.Equal(2_500_000m, result.Value.InitialBalance);
        Assert.Equal("Lương", result.Value.Description);
    }

    [Fact]
    public void CategoryForm_ValidateNew_HandlesBlankAndValidNames()
    {
        Assert.False(CategoryForm.ValidateNew("", 0).IsValid);

        var income = CategoryForm.ValidateNew("  Thưởng  ", 1);
        Assert.True(income.IsValid);
        Assert.Equal("Thưởng", income.Value!.Name);
        Assert.Equal(TransactionType.Income, income.Value.Type);
    }

    [Fact]
    public void MonthlyBudgetForm_ValidAndInvalidValues()
    {
        Assert.False(MonthlyBudgetForm.Validate("0").IsValid);
        Assert.False(MonthlyBudgetForm.Validate("-100").IsValid);
        Assert.False(MonthlyBudgetForm.Validate("abc").IsValid);

        var ok = MonthlyBudgetForm.Validate("15,000,000");
        Assert.True(ok.IsValid);
        Assert.Equal(15_000_000m, ok.Value);
    }
}
