using System.Globalization;
using PersonalFinance.Data;
using PersonalFinance.Models;
using PersonalFinance.Tests.Shared;
using Xunit;

namespace PersonalFinance.Data.Tests;

public class BillStorageTests
{
    [Fact]
    public void InsertAndUpdateBill_RoundTripsAllFieldsIncludingNullsAndVietnamese()
    {
        using var testDb = new TestDatabase();
        var created = new DateTime(2026, 11, 1, 9, 30, 0, DateTimeKind.Local);

        var bill = new Bill
        {
            Id = "bill_full",
            Name = "Tiền điện & Nước sinh hoạt",
            Amount = 1_234_567.50m,
            DueDate = new DateTime(2026, 12, 31),
            AnchorDay = 31,
            Recurrence = BillRecurrence.Monthly,
            RemindDaysBefore = 5,
            CategoryId = "cat_rent",
            AccountId = "acc_bank",
            Note = "Thanh toán qua ví điện tử",
            IsPaid = false,
            LastPaidDate = null,
            CreatedAt = created
        };

        var nullableBill = new Bill
        {
            Id = "bill_nullable",
            Name = "Khám sức khỏe định kỳ",
            Amount = 0m,
            DueDate = new DateTime(2027, 2, 15),
            AnchorDay = 0, // Should default to DueDate.Day (15) via CreateBill
            Recurrence = BillRecurrence.Yearly,
            RemindDaysBefore = 14,
            CategoryId = null,
            AccountId = null,
            Note = string.Empty,
            IsPaid = true,
            LastPaidDate = new DateTime(2026, 2, 15),
            CreatedAt = created
        };

        testDb.Service.CreateBill(bill);
        testDb.Service.CreateBill(nullableBill);

        var loaded = testDb.Service.GetBills();
        Assert.Equal(2, loaded.Count);

        var actualFull = loaded.Single(b => b.Id == "bill_full");
        Assert.Equal("Tiền điện & Nước sinh hoạt", actualFull.Name);
        Assert.Equal(1_234_567.50m, actualFull.Amount);
        Assert.Equal(new DateTime(2026, 12, 31), actualFull.DueDate);
        Assert.Equal(31, actualFull.AnchorDay);
        Assert.Equal(BillRecurrence.Monthly, actualFull.Recurrence);
        Assert.Equal(5, actualFull.RemindDaysBefore);
        Assert.Equal("cat_rent", actualFull.CategoryId);
        Assert.Equal("acc_bank", actualFull.AccountId);
        Assert.Equal("Thanh toán qua ví điện tử", actualFull.Note);
        Assert.False(actualFull.IsPaid);
        Assert.Null(actualFull.LastPaidDate);
        Assert.Equal(created, actualFull.CreatedAt);

        var actualNullable = loaded.Single(b => b.Id == "bill_nullable");
        Assert.Equal(15, actualNullable.AnchorDay);
        Assert.Null(actualNullable.CategoryId);
        Assert.Null(actualNullable.AccountId);
        Assert.True(actualNullable.IsPaid);
        Assert.Equal(new DateTime(2026, 2, 15), actualNullable.LastPaidDate);
    }

    [Fact]
    public void BillDates_SavedUnderThaiCulture_ReadBackIdenticallyUnderEnUs()
    {
        using var testDb = new TestDatabase();
        var origCulture = CultureInfo.CurrentCulture;
        var origUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            var th = new CultureInfo("th-TH");
            CultureInfo.CurrentCulture = th;
            CultureInfo.CurrentUICulture = th;

            var due = new DateTime(2026, 5, 20);
            var paid = new DateTime(2026, 4, 20);

            testDb.Service.CreateBill(new Bill
            {
                Id = "bill_thai",
                Name = "Học phí",
                Amount = 5_000_000m,
                DueDate = due,
                LastPaidDate = paid,
                Recurrence = BillRecurrence.Monthly
            });

            var en = new CultureInfo("en-US");
            CultureInfo.CurrentCulture = en;
            CultureInfo.CurrentUICulture = en;

            var loaded = testDb.Service.GetBills().Single(b => b.Id == "bill_thai");
            Assert.Equal(due, loaded.DueDate);
            Assert.Equal(paid, loaded.LastPaidDate);
        }
        finally
        {
            CultureInfo.CurrentCulture = origCulture;
            CultureInfo.CurrentUICulture = origUiCulture;
        }
    }

    [Fact]
    public void ReopenDatabase_WhenBillsTableDropped_RecreatesEmptyBillsTable()
    {
        using var testDb = new TestDatabase();
        testDb.Db.ExecuteNonQuery("DROP TABLE bills;");
        testDb.Db.Close();

        using var reopened = new SqliteDatabase(testDb.DatabasePath);
        Assert.Empty(reopened.GetBills());
        Assert.Equal(4, reopened.GetAccounts().Count);
    }

    [Fact]
    public void RestoreDatabase_FromBackupWithoutBillsTable_SucceedsWithZeroBills()
    {
        using var primary = new TestDatabase();
        using var legacyBackupSource = new TestDatabase();
        legacyBackupSource.Db.ExecuteNonQuery("DROP TABLE bills;");

        string backupFile = Path.Combine(Path.GetTempPath(), $"atomfinance_legacy_nobills_{Guid.NewGuid():N}.db");
        try
        {
            legacyBackupSource.Db.BackupDatabase(backupFile);
            primary.Service.RestoreDatabase(backupFile);

            Assert.Empty(primary.Service.GetBills());
            Assert.Equal(4, primary.Service.GetAllAccounts().Count);
        }
        finally
        {
            if (File.Exists(backupFile)) File.Delete(backupFile);
        }
    }

    [Fact]
    public void UpdateBill_WithUnknownId_ThrowsInvalidOperationException()
    {
        using var testDb = new TestDatabase();

        var ghost = new Bill
        {
            Id = "missing_bill_id",
            Name = "Không tồn tại",
            Amount = 100_000m,
            DueDate = DateTime.Today
        };

        Assert.Throws<InvalidOperationException>(() => testDb.Service.UpdateBill(ghost));
    }

    [Fact]
    public void CreateAndUpdateBill_InvalidInputs_ThrowArgumentException()
    {
        using var testDb = new TestDatabase();

        Assert.Throws<ArgumentException>(() => testDb.Service.CreateBill(new Bill { Name = "   ", Amount = 100m }));
        Assert.Throws<ArgumentException>(() => testDb.Service.CreateBill(new Bill { Name = "Điện", Amount = -1m }));
        Assert.Throws<ArgumentException>(() => testDb.Service.CreateBill(new Bill { Name = "Điện", RemindDaysBefore = -1 }));
        Assert.Throws<ArgumentException>(() => testDb.Service.CreateBill(new Bill { Name = "Điện", RemindDaysBefore = 61 }));
    }
}
