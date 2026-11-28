using PersonalFinance.Models;
using PersonalFinance.Tests.Shared;
using Xunit;

namespace PersonalFinance.Data.Tests;

public class BillPaymentTests
{
    [Fact]
    public void PayBill_MonthlyWithRecordTransaction_CreatesExpenseLowersBalanceMovesDueDateAndRaisesDataChangedOnce()
    {
        using var testDb = new TestDatabase();
        var bankBefore = testDb.Service.GetAllAccounts().Single(a => a.Id == "acc_bank");
        int txCountBefore = testDb.Service.GetTransactions().Count;

        var bill = new Bill
        {
            Id = "bill_electric",
            Name = "Tiền điện",
            Amount = 1_200_000m,
            DueDate = new DateTime(2026, 1, 31),
            AnchorDay = 31,
            Recurrence = BillRecurrence.Monthly,
            CategoryId = "cat_rent",
            AccountId = "acc_bank"
        };
        testDb.Service.CreateBill(bill);

        int eventCount = 0;
        testDb.Service.DataChanged += (_, _) => eventCount++;

        var paidDate = new DateTime(2026, 1, 30);
        var updated = testDb.Service.PayBill("bill_electric", paidDate, 1_200_000m, "acc_bank", recordTransaction: true);

        Assert.Equal(1, eventCount);
        Assert.False(updated.IsPaid);
        Assert.Equal(new DateTime(2026, 2, 28), updated.DueDate);
        Assert.Equal(paidDate.Date, updated.LastPaidDate);

        var bankAfter = testDb.Service.GetAllAccounts().Single(a => a.Id == "acc_bank");
        Assert.Equal(bankBefore.CurrentBalance - 1_200_000m, bankAfter.CurrentBalance);

        var txs = testDb.Service.GetTransactions();
        Assert.Equal(txCountBefore + 1, txs.Count);
        var createdTx = txs.Single(t => t.Note == "Thanh toán: Tiền điện");
        Assert.Equal(TransactionType.Expense, createdTx.Type);
        Assert.Equal(1_200_000m, createdTx.Amount);
        Assert.Equal("cat_rent", createdTx.CategoryId);
        Assert.Equal("acc_bank", createdTx.SourceAccountId);
    }

    [Fact]
    public void PayBill_OneTime_MarksBillPaid()
    {
        using var testDb = new TestDatabase();
        var due = new DateTime(2026, 12, 1);

        testDb.Service.CreateBill(new Bill
        {
            Id = "bill_once",
            Name = "Phí bảo trì",
            Amount = 500_000m,
            DueDate = due,
            Recurrence = BillRecurrence.None,
            AccountId = "acc_cash"
        });

        var updated = testDb.Service.PayBill("bill_once", new DateTime(2026, 12, 1), 500_000m, "acc_cash", recordTransaction: true);

        Assert.True(updated.IsPaid);
        Assert.Equal(due, updated.DueDate);
        Assert.Equal(new DateTime(2026, 12, 1), updated.LastPaidDate);
    }

    [Fact]
    public void PayBill_WithoutRecordTransaction_UpdatesBillWithoutCreatingTransaction()
    {
        using var testDb = new TestDatabase();
        var cashBefore = testDb.Service.GetAllAccounts().Single(a => a.Id == "acc_cash");
        int txCountBefore = testDb.Service.GetTransactions().Count;

        testDb.Service.CreateBill(new Bill
        {
            Id = "bill_skip_tx",
            Name = "Internet",
            Amount = 300_000m,
            DueDate = new DateTime(2026, 11, 15),
            Recurrence = BillRecurrence.Monthly
        });

        int eventCount = 0;
        testDb.Service.DataChanged += (_, _) => eventCount++;

        var updated = testDb.Service.PayBill("bill_skip_tx", new DateTime(2026, 11, 15), 0m, null, recordTransaction: false);

        Assert.Equal(1, eventCount);
        Assert.Equal(new DateTime(2026, 12, 15), updated.DueDate);
        Assert.Equal(txCountBefore, testDb.Service.GetTransactions().Count);
        Assert.Equal(cashBefore.CurrentBalance, testDb.Service.GetAllAccounts().Single(a => a.Id == "acc_cash").CurrentBalance);
    }

    [Fact]
    public void PayBill_UnknownBillOrRollback_LeavesTransactionsAndBalancesUntouched()
    {
        using var testDb = new TestDatabase();
        var cashBefore = testDb.Service.GetAllAccounts().Single(a => a.Id == "acc_cash");
        int txCountBefore = testDb.Service.GetTransactions().Count;

        Assert.Throws<InvalidOperationException>(() =>
            testDb.Service.PayBill("nonexistent", DateTime.Today, 100_000m, "acc_cash", recordTransaction: true));

        // Also verify direct SqliteDatabase.PayBill rolls back the inserted transaction when UpdateBill fails
        var orphanExpense = new Transaction
        {
            Id = "tx_should_rollback",
            TransactionDate = DateTime.Now,
            Amount = 999_000m,
            Type = TransactionType.Expense,
            SourceAccountId = "acc_cash",
            Note = "Rollback check"
        };
        var missingBill = new Bill { Id = "missing_bill", Name = "Ghost", DueDate = DateTime.Today };

        Assert.Throws<InvalidOperationException>(() => testDb.Db.PayBill(missingBill, orphanExpense));

        Assert.Equal(txCountBefore, testDb.Service.GetTransactions().Count);
        Assert.Equal(cashBefore.CurrentBalance, testDb.Service.GetAllAccounts().Single(a => a.Id == "acc_cash").CurrentBalance);
    }

    [Fact]
    public void PayBill_WhenBillCategoryWasDeleted_FallsBackToNullCategory()
    {
        using var testDb = new TestDatabase();
        var tempCat = new Category { Id = "cat_temp_bill", Name = "Danh mục tạm", Type = TransactionType.Expense };
        testDb.Service.CreateCategory(tempCat);

        testDb.Service.CreateBill(new Bill
        {
            Id = "bill_deleted_cat",
            Name = "Phí thẻ",
            Amount = 200_000m,
            DueDate = new DateTime(2026, 11, 20),
            Recurrence = BillRecurrence.Monthly,
            CategoryId = "cat_temp_bill",
            AccountId = "acc_bank"
        });

        Assert.True(testDb.Service.DeleteCategory("cat_temp_bill", out string err), err);

        testDb.Service.PayBill("bill_deleted_cat", new DateTime(2026, 11, 20), 200_000m, "acc_bank", recordTransaction: true);

        var createdTx = testDb.Service.GetTransactions().Single(t => t.Note == "Thanh toán: Phí thẻ");
        Assert.Null(createdTx.CategoryId);
    }
}
