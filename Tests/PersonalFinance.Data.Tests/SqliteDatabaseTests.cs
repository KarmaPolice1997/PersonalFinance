using System.Globalization;
using AtomFinance.WinUI.Data;
using AtomFinance.WinUI.Models;
using PersonalFinance.Tests.Shared;
using Xunit;

namespace PersonalFinance.Data.Tests;

public class SqliteDatabaseTests
{
    [Fact]
    public void NewDatabase_StartsCleanWithStarterCategoriesOnly()
    {
        using var testDb = new TestDatabase();

        Assert.Empty(testDb.Db.GetAccounts());
        Assert.Equal(8, testDb.Db.GetCategories().Count);
        Assert.Empty(testDb.Db.GetTransactions());
        Assert.Equal(1, testDb.Db.ExecuteScalarInt("PRAGMA user_version;"));
    }

    [Fact]
    public void SeedDemoSqlScript_PopulatesAccountsCategoriesTransactionsAndExactBalances()
    {
        using var testDb = new TestDatabase();
        string seedSqlPath = Path.Combine(AppContext.BaseDirectory, "scripts", "seed-demo.sql");
        Assert.True(File.Exists(seedSqlPath), $"Expected seed SQL script at {seedSqlPath}");

        testDb.Db.ExecuteNonQuery(File.ReadAllText(seedSqlPath));

        var accounts = testDb.Db.GetAccounts().ToDictionary(a => a.Id);
        Assert.Equal(4, accounts.Count);
        Assert.Equal(8, testDb.Db.GetCategories().Count);
        Assert.Equal(5, testDb.Db.GetTransactions().Count);

        Assert.Equal(3_670_000m, accounts["acc_cash"].CurrentBalance);
        Assert.Equal(39_500_000m, accounts["acc_bank"].CurrentBalance);
        Assert.Equal(1_500_000m, accounts["acc_momo"].CurrentBalance);
        Assert.Equal(50_000_000m, accounts["acc_save"].CurrentBalance);

        testDb.Db.RecalculateBalances();
        var recalculated = testDb.Db.GetAccounts().ToDictionary(a => a.Id);
        Assert.Equal(3_670_000m, recalculated["acc_cash"].CurrentBalance);
        Assert.Equal(39_500_000m, recalculated["acc_bank"].CurrentBalance);
    }

    [Fact]
    public void InsertAndReadTransactions_ThousandWithGcCollect_RoundTripsEveryField()
    {
        using var testDb = new TestDatabase(seedDemoData: true);
        var baseDate = new DateTime(2025, 6, 1, 8, 15, 30);
        var inserted = new List<Transaction>(1000);

        for (int i = 0; i < 1000; i++)
        {
            var type = (TransactionType)(i % 3);
            var tx = new Transaction
            {
                Id = $"tx_rt_{i:D4}",
                TransactionDate = baseDate.AddMinutes(i),
                Amount = 10_000m + i * 123.45m,
                Type = type,
                CategoryId = (i % 5 == 0 || type == TransactionType.Transfer) ? null : "cat_food",
                SourceAccountId = "acc_cash",
                DestinationAccountId = type == TransactionType.Transfer ? "acc_bank" : null,
                Note = $"Ghi chú #{i} — Ăn uống & Cà phê ₫",
                CreatedAt = baseDate.AddSeconds(i)
            };

            inserted.Add(tx);
            testDb.Db.InsertTransaction(tx, recalculate: false);

            if (i % 100 == 0)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        testDb.Db.RecalculateBalances();
        var all = testDb.Db.GetTransactions().ToDictionary(t => t.Id);

        foreach (var expected in inserted)
        {
            Assert.True(all.TryGetValue(expected.Id, out var actual), $"Missing transaction {expected.Id}");
            Assert.Equal(expected.TransactionDate, actual.TransactionDate);
            Assert.Equal(expected.Amount, actual.Amount);
            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.CategoryId, actual.CategoryId);
            Assert.Equal(expected.SourceAccountId, actual.SourceAccountId);
            Assert.Equal(expected.DestinationAccountId, actual.DestinationAccountId);
            Assert.Equal(expected.Note, actual.Note);
            Assert.Equal(expected.CreatedAt, actual.CreatedAt);
        }
    }

    [Fact]
    public void AccountAndSetting_RoundTrip_PreservesUnicodeAndBalances()
    {
        using var testDb = new TestDatabase();

        var acc = new Account
        {
            Id = "acc_roundtrip",
            Name = "Ví Tiết Kiệm Đặc Biệt — VND",
            Type = AccountType.CreditCard,
            InitialBalance = 12_345_678.90m,
            CurrentBalance = 12_345_678.90m,
            Currency = "VND",
            Description = "Mô tả tiếng Việt có dấu ăâêôơưđ"
        };

        testDb.Db.InsertAccount(acc);

        acc.Name = "Ví Đã Cập Nhật";
        acc.InitialBalance = 9_876_543.21m;
        acc.Currency = "USD";
        acc.Description = "Ghi chú mới";
        testDb.Db.UpdateAccount(acc);

        var loaded = testDb.Db.GetAccounts().Single(a => a.Id == "acc_roundtrip");
        Assert.Equal("Ví Đã Cập Nhật", loaded.Name);
        Assert.Equal(AccountType.CreditCard, loaded.Type);
        Assert.Equal(9_876_543.21m, loaded.InitialBalance);
        Assert.Equal("USD", loaded.Currency);
        Assert.Equal("Ghi chú mới", loaded.Description);

        testDb.Db.SetSetting("Custom_Key_TiếngViệt", "Giá trị thử nghiệm 123");
        Assert.Equal("Giá trị thử nghiệm 123", testDb.Db.GetSetting("Custom_Key_TiếngViệt"));
    }

    [Fact]
    public void Open_NonExistentDirectory_ThrowsInvalidOperationException()
    {
        string missingDirPath = Path.Combine(
            Path.GetTempPath(),
            $"atomfinance_missing_{Guid.NewGuid():N}",
            "nested",
            "db.sqlite");

        Assert.Throws<InvalidOperationException>(() => new SqliteDatabase(missingDirPath));
    }

    [Fact]
    public void ReopenDatabase_AfterDeletingAllTransactionsAndAccounts_DoesNotCrashOrReseed()
    {
        using var testDb = new TestDatabase(seedDemoData: true);

        foreach (var tx in testDb.Db.GetTransactions())
        {
            testDb.Db.DeleteTransaction(tx.Id);
        }

        foreach (var acc in testDb.Db.GetAccounts())
        {
            Assert.True(testDb.Db.DeleteAccount(acc.Id, out string err), err);
        }

        testDb.Db.Close();

        using var reopened = new SqliteDatabase(testDb.DatabasePath);
        Assert.Empty(reopened.GetAccounts());
        Assert.Empty(reopened.GetTransactions());
        Assert.Equal(8, reopened.GetCategories().Count);
    }

    [Fact]
    public void ExistingDatabase_WithUserVersionZero_IsNotReseededAndVersionBecomesOne()
    {
        using var testDb = new TestDatabase(seedDemoData: true);
        testDb.Db.ExecuteNonQuery("PRAGMA user_version = 0;");
        int expectedAccounts = testDb.Db.GetAccounts().Count;
        int expectedCategories = testDb.Db.GetCategories().Count;
        int expectedTransactions = testDb.Db.GetTransactions().Count;
        testDb.Db.Close();

        using var reopened = new SqliteDatabase(testDb.DatabasePath);
        Assert.Equal(expectedAccounts, reopened.GetAccounts().Count);
        Assert.Equal(expectedCategories, reopened.GetCategories().Count);
        Assert.Equal(expectedTransactions, reopened.GetTransactions().Count);
        Assert.Equal(1, reopened.ExecuteScalarInt("PRAGMA user_version;"));

        foreach (var tx in reopened.GetTransactions())
        {
            reopened.DeleteTransaction(tx.Id);
        }
        foreach (var acc in reopened.GetAccounts())
        {
            Assert.True(reopened.DeleteAccount(acc.Id, out string err), err);
        }
        reopened.Close();

        using var reopenedAgain = new SqliteDatabase(testDb.DatabasePath);
        Assert.Empty(reopenedAgain.GetAccounts());
    }

    [Fact]
    public void Dates_WrittenUnderThaiBuddhistCulture_ReadBackIdenticallyUnderEnUs()
    {
        using var testDb = new TestDatabase(seedDemoData: true);
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            var thCulture = new CultureInfo("th-TH");
            CultureInfo.CurrentCulture = thCulture;
            CultureInfo.CurrentUICulture = thCulture;

            var targetDate = new DateTime(2025, 3, 15, 14, 30, 0);
            var tx = new Transaction
            {
                Id = "tx_thai_culture",
                TransactionDate = targetDate,
                Amount = 120_000m,
                Type = TransactionType.Expense,
                CategoryId = "cat_food",
                SourceAccountId = "acc_cash",
                Note = "Thai culture date test",
                CreatedAt = new DateTime(2025, 3, 15, 7, 30, 0, DateTimeKind.Utc)
            };
            testDb.Db.InsertTransaction(tx);

            var enCulture = new CultureInfo("en-US");
            CultureInfo.CurrentCulture = enCulture;
            CultureInfo.CurrentUICulture = enCulture;

            var loaded = testDb.Db.GetTransactions().Single(t => t.Id == "tx_thai_culture");
            Assert.Equal(targetDate, loaded.TransactionDate);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void Dates_StandardFormatAndCreatedAtKindAndCorruptFallback_WorkAsExpected()
    {
        using var testDb = new TestDatabase(seedDemoData: true);

        var utcCreated = new DateTime(2025, 4, 1, 9, 0, 0, DateTimeKind.Utc);
        var localCreated = new DateTime(2025, 4, 2, 10, 0, 0, DateTimeKind.Local);

        testDb.Db.InsertTransaction(new Transaction
        {
            Id = "tx_kind_utc",
            TransactionDate = new DateTime(2025, 3, 15, 14, 30, 0),
            Amount = 50_000m,
            Type = TransactionType.Expense,
            CategoryId = "cat_food",
            SourceAccountId = "acc_cash",
            CreatedAt = utcCreated
        });

        testDb.Db.InsertTransaction(new Transaction
        {
            Id = "tx_kind_local",
            TransactionDate = new DateTime(2025, 3, 16, 15, 45, 0),
            Amount = 60_000m,
            Type = TransactionType.Expense,
            CategoryId = "cat_food",
            SourceAccountId = "acc_cash",
            CreatedAt = localCreated
        });

        testDb.Db.ExecuteNonQuery(
            "INSERT INTO transactions (id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at) " +
            "VALUES ('tx_raw_std', '2025-03-15 14:30:00', 1000, 0, 'cat_food', 'acc_cash', NULL, 'raw', '2025-03-15T14:30:00.0000000Z');");

        testDb.Db.ExecuteNonQuery(
            "INSERT INTO transactions (id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at) " +
            "VALUES ('tx_corrupt_date', 'not-a-valid-date', 1000, 0, 'cat_food', 'acc_cash', NULL, 'bad', '2025-05-01T12:00:00.0000000Z');");

        var all = testDb.Db.GetTransactions().ToDictionary(t => t.Id);

        Assert.Equal(DateTimeKind.Utc, all["tx_kind_utc"].CreatedAt.Kind);
        Assert.Equal(utcCreated, all["tx_kind_utc"].CreatedAt);
        Assert.Equal(DateTimeKind.Local, all["tx_kind_local"].CreatedAt.Kind);
        Assert.Equal(localCreated, all["tx_kind_local"].CreatedAt);
        Assert.Equal(new DateTime(2025, 3, 15, 14, 30, 0), all["tx_raw_std"].TransactionDate);
        Assert.Equal(all["tx_corrupt_date"].CreatedAt, all["tx_corrupt_date"].TransactionDate);
    }

    [Fact]
    public void RestoreDatabase_FromValidBackup_RestoresAccountsAndCreatesSafetyBackup()
    {
        using var primary = new TestDatabase();
        using var secondary = new TestDatabase();

        secondary.Db.InsertAccount(new Account
        {
            Id = "acc_secondary_only",
            Name = "Ví Từ Bản Sao Lưu",
            Type = AccountType.Bank,
            InitialBalance = 7_500_000m,
            CurrentBalance = 7_500_000m
        });

        string backupFile = Path.Combine(Path.GetTempPath(), $"atomfinance_backup_{Guid.NewGuid():N}.db");
        try
        {
            secondary.Db.BackupDatabase(backupFile);
            primary.Service.RestoreDatabase(backupFile);

            Assert.Contains(primary.Db.GetAccounts(), a => a.Id == "acc_secondary_only" && a.Name == "Ví Từ Bản Sao Lưu");
            Assert.True(File.Exists(primary.DatabasePath + ".before-restore.bak"));
        }
        finally
        {
            if (File.Exists(backupFile)) File.Delete(backupFile);
        }
    }

    [Fact]
    public void RestoreDatabase_WithNonSqliteFile_ThrowsAndPreservesOriginalData()
    {
        using var primary = new TestDatabase();
        primary.Db.InsertAccount(new Account
        {
            Id = "acc_keep_me",
            Name = "Ví Cần Giữ",
            Type = AccountType.Cash,
            InitialBalance = 1_000_000m,
            CurrentBalance = 1_000_000m
        });

        string invalidFile = Path.Combine(Path.GetTempPath(), $"atomfinance_invalid_{Guid.NewGuid():N}.db");
        File.WriteAllText(invalidFile, new string('X', 256));

        bool dataChangedRaised = false;
        primary.Service.DataChanged += (_, _) => dataChangedRaised = true;

        try
        {
            Assert.Throws<InvalidOperationException>(() => primary.Service.RestoreDatabase(invalidFile));
            Assert.True(dataChangedRaised);
            Assert.Contains(primary.Db.GetAccounts(), a => a.Id == "acc_keep_me");
            Assert.False(File.Exists(primary.DatabasePath + ".restore-tmp"));
        }
        finally
        {
            if (File.Exists(invalidFile)) File.Delete(invalidFile);
        }
    }

    [Fact]
    public void RestoreDatabase_WithMissingAppTable_ThrowsAndPreservesOriginalData()
    {
        using var primary = new TestDatabase(seedDemoData: true);
        using var incomplete = new TestDatabase();
        incomplete.Db.ExecuteNonQuery("DROP TABLE settings;");

        string incompleteBackup = Path.Combine(Path.GetTempPath(), $"atomfinance_incomplete_{Guid.NewGuid():N}.db");
        try
        {
            incomplete.Db.BackupDatabase(incompleteBackup);
            Assert.Throws<InvalidOperationException>(() => primary.Service.RestoreDatabase(incompleteBackup));
            Assert.Equal(4, primary.Db.GetAccounts().Count);
            Assert.False(File.Exists(primary.DatabasePath + ".restore-tmp"));
        }
        finally
        {
            if (File.Exists(incompleteBackup)) File.Delete(incompleteBackup);
        }
    }

    [Fact]
    public void RestoreDatabase_WithMismatchedTableSchema_ThrowsAndPreservesOriginalData()
    {
        using var primary = new TestDatabase(seedDemoData: true);
        using var mismatched = new TestDatabase();
        mismatched.Db.ExecuteNonQuery("DROP TABLE accounts; CREATE TABLE accounts (id TEXT PRIMARY KEY, wrong_col TEXT);");

        string mismatchedBackup = Path.Combine(Path.GetTempPath(), $"atomfinance_mismatch_{Guid.NewGuid():N}.db");
        try
        {
            mismatched.Db.BackupDatabase(mismatchedBackup);
            Assert.Throws<InvalidOperationException>(() => primary.Service.RestoreDatabase(mismatchedBackup));
            Assert.Equal(4, primary.Db.GetAccounts().Count);
            Assert.False(File.Exists(primary.DatabasePath + ".restore-tmp"));
        }
        finally
        {
            if (File.Exists(mismatchedBackup)) File.Delete(mismatchedBackup);
        }
    }

    [Fact]
    public void RecalculateBalances_WithTransferTransactions_DebitsSourceAndCreditsDestination()
    {
        using var testDb = new TestDatabase(seedDemoData: true);

        decimal beforeCash = testDb.Db.GetAccounts().Single(a => a.Id == "acc_cash").CurrentBalance;
        decimal beforeBank = testDb.Db.GetAccounts().Single(a => a.Id == "acc_bank").CurrentBalance;

        var transfer = new Transaction
        {
            Id = "tx_transfer_test",
            TransactionDate = DateTime.Today,
            Amount = 500_000m,
            Type = TransactionType.Transfer,
            SourceAccountId = "acc_bank",
            DestinationAccountId = "acc_cash",
            Note = "Rút tiền test"
        };

        testDb.Db.InsertTransaction(transfer);
        Assert.Equal(beforeBank - 500_000m, testDb.Db.GetAccounts().Single(a => a.Id == "acc_bank").CurrentBalance);
        Assert.Equal(beforeCash + 500_000m, testDb.Db.GetAccounts().Single(a => a.Id == "acc_cash").CurrentBalance);

        transfer.Amount = 750_000m;
        testDb.Db.UpdateTransaction(transfer);
        Assert.Equal(beforeBank - 750_000m, testDb.Db.GetAccounts().Single(a => a.Id == "acc_bank").CurrentBalance);
        Assert.Equal(beforeCash + 750_000m, testDb.Db.GetAccounts().Single(a => a.Id == "acc_cash").CurrentBalance);

        testDb.Db.DeleteTransaction(transfer.Id);
        Assert.Equal(beforeBank, testDb.Db.GetAccounts().Single(a => a.Id == "acc_bank").CurrentBalance);
        Assert.Equal(beforeCash, testDb.Db.GetAccounts().Single(a => a.Id == "acc_cash").CurrentBalance);
    }

    [Fact]
    public void RestoreDatabaseCore_WhenSwapFailsAfterMovingLiveDatabase_RollsBackOriginalData()
    {
        using var primary = new TestDatabase();
        using var replacement = new TestDatabase();

        primary.Db.InsertAccount(new Account
        {
            Id = "acc_keep_rollback",
            Name = "Ví giữ lại khi lỗi swap",
            InitialBalance = 777_000m,
            CurrentBalance = 777_000m
        });

        string validBackup = Path.Combine(Path.GetTempPath(), $"atomfinance_rollback_{Guid.NewGuid():N}.db");
        try
        {
            replacement.Db.BackupDatabase(validBackup);

            var ex = Assert.Throws<InvalidOperationException>(() =>
                primary.Db.RestoreDatabaseCore(validBackup, () => throw new IOException("Simulated swap I/O failure")));

            Assert.Contains("Simulated swap I/O failure", ex.Message);
            Assert.Contains(primary.Db.GetAccounts(), a => a.Id == "acc_keep_rollback");
            Assert.False(File.Exists(primary.DatabasePath + ".restore-tmp"));
        }
        finally
        {
            if (File.Exists(validBackup)) File.Delete(validBackup);
        }
    }

    [Fact]
    public void RestoreDatabaseCore_WithStaleBeforeRestoreBackup_NeverRollsBackToStaleData()
    {
        using var primary = new TestDatabase();
        using var stale = new TestDatabase();
        using var replacement = new TestDatabase();

        stale.Db.InsertAccount(new Account
        {
            Id = "acc_stale_old",
            Name = "Ví cũ không được phép khôi phục nhầm",
            InitialBalance = 111_000m,
            CurrentBalance = 111_000m
        });
        stale.Db.BackupDatabase(primary.DatabasePath + ".before-restore.bak");

        primary.Db.InsertAccount(new Account
        {
            Id = "acc_live_current",
            Name = "Ví hiện tại cần giữ",
            InitialBalance = 999_000m,
            CurrentBalance = 999_000m
        });

        string validBackup = Path.Combine(Path.GetTempPath(), $"atomfinance_stale_guard_{Guid.NewGuid():N}.db");
        try
        {
            replacement.Db.BackupDatabase(validBackup);

            Assert.Throws<InvalidOperationException>(() =>
                primary.Db.RestoreDatabaseCore(validBackup, () => throw new IOException("Simulated swap failure")));

            var accounts = primary.Db.GetAccounts();
            Assert.Contains(accounts, a => a.Id == "acc_live_current");
            Assert.DoesNotContain(accounts, a => a.Id == "acc_stale_old");
        }
        finally
        {
            if (File.Exists(validBackup)) File.Delete(validBackup);
        }
    }
}
