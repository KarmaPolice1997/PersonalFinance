using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using AtomFinance.WinUI.Models;

namespace AtomFinance.WinUI.Data;

public class SqliteDatabase : IDisposable
{
    private readonly string _dbPath;
    private readonly string _connectionString;
    private SqliteConnection? _connection;

    static SqliteDatabase()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
    }

    public string DatabasePath => _dbPath;

    public SqliteDatabase(string? dbPath = null)
    {
        if (dbPath != null)
        {
            _dbPath = dbPath;
        }
        else
        {
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AtomFinance");
            Directory.CreateDirectory(appDataDir);

            string defaultDbPath = Path.Combine(appDataDir, "personal_finance.db");
            string legacyDbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "personal_finance.db");
            if (!File.Exists(defaultDbPath) && File.Exists(legacyDbPath))
            {
                try
                {
                    File.Copy(legacyDbPath, defaultDbPath, overwrite: false);
                }
                catch
                {
                    // Ignore migration copy failure if destination was created concurrently or source is inaccessible
                }
            }

            _dbPath = defaultDbPath;
        }

        // Disable pooling so Close() releases file handles immediately on Windows for backup/restore/test cleanup.
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        Open();
        InitializeSchema();
        SeedIfEmpty();
    }

    private void Open()
    {
        if (_connection != null) return;

        var conn = new SqliteConnection(_connectionString);
        try
        {
            conn.Open();
            _connection = conn;
        }
        catch (SqliteException ex)
        {
            conn.Dispose();
            throw new InvalidOperationException($"Không thể mở cơ sở dữ liệu SQLite: {ex.Message}", ex);
        }
    }

    public void Close()
    {
        if (_connection != null)
        {
            _connection.Close();
            _connection.Dispose();
            _connection = null;
        }
    }

    private SqliteConnection RequireOpenConnection()
    {
        Open();
        return _connection!;
    }

    private static void BindParameters(SqliteCommand cmd, (string Name, object? Value)[] parameters)
    {
        foreach (var (name, value) in parameters)
        {
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }
    }

    private int Execute(string sql, SqliteTransaction? tx = null, params (string Name, object? Value)[] parameters)
    {
        var conn = tx?.Connection ?? RequireOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        BindParameters(cmd, parameters);
        try
        {
            return cmd.ExecuteNonQuery();
        }
        catch (SqliteException ex)
        {
            throw new InvalidOperationException($"Lỗi thực thi SQL: {ex.Message}\nQuery: {sql}", ex);
        }
    }

    public void ExecuteNonQuery(string sql) => Execute(sql);

    public int ExecuteScalarInt(string sql) => ExecuteScalarInt(sql, null);

    private int ExecuteScalarInt(string sql, SqliteTransaction? tx, params (string Name, object? Value)[] parameters)
    {
        var conn = tx?.Connection ?? RequireOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        BindParameters(cmd, parameters);
        try
        {
            object? result = cmd.ExecuteScalar();
            return result is null or DBNull ? 0 : Convert.ToInt32(result, CultureInfo.InvariantCulture);
        }
        catch (SqliteException ex)
        {
            throw new InvalidOperationException($"Lỗi thực thi SQL: {ex.Message}\nQuery: {sql}", ex);
        }
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, SqliteTransaction? tx = null, params (string Name, object? Value)[] parameters)
    {
        var conn = tx?.Connection ?? RequireOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        BindParameters(cmd, parameters);

        try
        {
            var list = new List<T>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(map(reader));
            }
            return list;
        }
        catch (SqliteException ex)
        {
            throw new InvalidOperationException($"Lỗi truy vấn SQL: {ex.Message}\nQuery: {sql}", ex);
        }
    }

    private void RunInTransaction(Action<SqliteTransaction> action)
    {
        var conn = RequireOpenConnection();
        using var tx = conn.BeginTransaction();
        try
        {
            action(tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static string? GetNullableString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static decimal GetRoundedDecimal(SqliteDataReader reader, int ordinal) =>
        Math.Round((decimal)reader.GetDouble(ordinal), 2, MidpointRounding.AwayFromZero);

    private void InitializeSchema()
    {
        const string ddl = @"
            CREATE TABLE IF NOT EXISTS accounts (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                type INTEGER NOT NULL,
                initial_balance REAL NOT NULL,
                current_balance REAL NOT NULL,
                currency TEXT NOT NULL,
                description TEXT
            );

            CREATE TABLE IF NOT EXISTS categories (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                type INTEGER NOT NULL,
                description TEXT
            );

            CREATE TABLE IF NOT EXISTS transactions (
                id TEXT PRIMARY KEY,
                tx_date TEXT NOT NULL,
                amount REAL NOT NULL,
                type INTEGER NOT NULL,
                category_id TEXT,
                source_account_id TEXT,
                dest_account_id TEXT,
                note TEXT,
                created_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );";
        Execute(ddl);
    }

    private void SeedIfEmpty()
    {
        if (ExecuteScalarInt("PRAGMA user_version;") >= 1) return;

        bool hasExistingData =
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM accounts LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM categories LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM transactions LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM settings LIMIT 1);") != 0;

        if (hasExistingData)
        {
            Execute("PRAGMA user_version = 1;");
            return;
        }

        RunInTransaction(tx =>
        {
            Account[] accounts =
            [
                new() { Id = "acc_cash", Name = "Ví tiền mặt", Type = AccountType.Cash, InitialBalance = 3000000, CurrentBalance = 3000000, Description = "Tiêu dùng hằng ngày" },
                new() { Id = "acc_bank", Name = "Ngân hàng Vietcombank", Type = AccountType.Bank, InitialBalance = 25000000, CurrentBalance = 25000000, Description = "Nhận lương & Thanh toán" },
                new() { Id = "acc_momo", Name = "Ví MoMo", Type = AccountType.EWallet, InitialBalance = 1500000, CurrentBalance = 1500000, Description = "Thanh toán hoá đơn" },
                new() { Id = "acc_save", Name = "Sổ tiết kiệm", Type = AccountType.Savings, InitialBalance = 50000000, CurrentBalance = 50000000, Description = "Quỹ dự phòng dài hạn" }
            ];
            foreach (var a in accounts) InsertAccountCore(a, tx);

            Category[] categories =
            [
                new() { Id = "cat_food", Name = "Ăn uống & Cà phê", Type = TransactionType.Expense, Description = "Bữa ăn, tiệc tùng, cà phê" },
                new() { Id = "cat_rent", Name = "Tiền nhà & Điện nước", Type = TransactionType.Expense, Description = "Sinh hoạt phí cố định" },
                new() { Id = "cat_trans", Name = "Xăng xe & Đi lại", Type = TransactionType.Expense, Description = "Bảo dưỡng, đổ xăng, xe công nghệ" },
                new() { Id = "cat_shop", Name = "Mua sắm cá nhân", Type = TransactionType.Expense, Description = "Quần áo, đồ dùng gia đình" },
                new() { Id = "cat_health", Name = "Y tế & Sức khỏe", Type = TransactionType.Expense, Description = "Thuốc men, khám sức khỏe" },
                new() { Id = "cat_salary", Name = "Lương hàng tháng", Type = TransactionType.Income, Description = "Thu nhập chính" },
                new() { Id = "cat_bonus", Name = "Thưởng & Dự án", Type = TransactionType.Income, Description = "Thu nhập ngoài giờ" },
                new() { Id = "cat_invest", Name = "Lãi suất & Đầu tư", Type = TransactionType.Income, Description = "Cổ tức, lãi ngân hàng" }
            ];
            foreach (var c in categories) InsertCategoryCore(c, tx);

            DateTime today = DateTime.Today;
            Transaction[] transactions =
            [
                new() { Id = "tx_1", TransactionDate = today.AddDays(-5), Amount = 20000000, Type = TransactionType.Income, CategoryId = "cat_salary", SourceAccountId = "acc_bank", Note = "Lương công ty" },
                new() { Id = "tx_2", TransactionDate = today.AddDays(-4), Amount = 4500000, Type = TransactionType.Expense, CategoryId = "cat_rent", SourceAccountId = "acc_bank", Note = "Tiền nhà tháng" },
                new() { Id = "tx_3", TransactionDate = today.AddDays(-3), Amount = 1000000, Type = TransactionType.Transfer, SourceAccountId = "acc_bank", DestinationAccountId = "acc_cash", Note = "Rút tiền mặt chi tiêu" },
                new() { Id = "tx_4", TransactionDate = today.AddDays(-2), Amount = 250000, Type = TransactionType.Expense, CategoryId = "cat_food", SourceAccountId = "acc_cash", Note = "Ăn trưa bạn bè" },
                new() { Id = "tx_5", TransactionDate = today.AddDays(-1), Amount = 80000, Type = TransactionType.Expense, CategoryId = "cat_trans", SourceAccountId = "acc_cash", Note = "Đổ xăng xe máy" }
            ];
            foreach (var t in transactions) InsertTransactionCore(t, tx);

            RecalculateBalancesInternal(tx);
            Execute("PRAGMA user_version = 1;", tx);
        });
    }

    #region Accounts CRUD
    public List<Account> GetAccounts() => GetAccounts(null);

    private List<Account> GetAccounts(SqliteTransaction? tx) => Query(
        "SELECT id, name, type, initial_balance, current_balance, currency, description FROM accounts ORDER BY name;",
        r => new Account
        {
            Id = r.GetString(0),
            Name = r.GetString(1),
            Type = (AccountType)r.GetInt32(2),
            InitialBalance = GetRoundedDecimal(r, 3),
            CurrentBalance = GetRoundedDecimal(r, 4),
            Currency = GetNullableString(r, 5) ?? "VND",
            Description = GetNullableString(r, 6) ?? string.Empty
        },
        tx);

    public void InsertAccount(Account a) => InsertAccountCore(a, null);

    private void InsertAccountCore(Account a, SqliteTransaction? tx) => Execute(
        "INSERT INTO accounts (id, name, type, initial_balance, current_balance, currency, description) VALUES ($id, $name, $type, $init, $curr, $cur, $desc);",
        tx,
        ("$id", a.Id),
        ("$name", a.Name),
        ("$type", (int)a.Type),
        ("$init", (double)a.InitialBalance),
        ("$curr", (double)a.CurrentBalance),
        ("$cur", a.Currency),
        ("$desc", a.Description));

    public void UpdateAccount(Account a) => RunInTransaction(tx =>
    {
        Execute(
            "UPDATE accounts SET name = $name, type = $type, initial_balance = $init, currency = $cur, description = $desc WHERE id = $id;",
            tx,
            ("$name", a.Name),
            ("$type", (int)a.Type),
            ("$init", (double)a.InitialBalance),
            ("$cur", a.Currency),
            ("$desc", a.Description),
            ("$id", a.Id));
        RecalculateBalancesInternal(tx);
    });

    public bool DeleteAccount(string id, out string error)
    {
        int hasTx = ExecuteScalarInt(
            "SELECT EXISTS(SELECT 1 FROM transactions WHERE source_account_id = $id OR dest_account_id = $id LIMIT 1);",
            null,
            ("$id", id));
        if (hasTx != 0)
        {
            error = "Không thể xóa tài khoản/ví đang có giao dịch phát sinh. Hãy xóa các giao dịch liên quan trước.";
            return false;
        }

        Execute("DELETE FROM accounts WHERE id = $id;", null, ("$id", id));
        error = string.Empty;
        return true;
    }
    #endregion

    #region Categories CRUD
    public List<Category> GetCategories(TransactionType? type = null)
    {
        string sql = type.HasValue
            ? "SELECT id, name, type, description FROM categories WHERE type = $type ORDER BY name;"
            : "SELECT id, name, type, description FROM categories ORDER BY name;";
        (string, object?)[] parameters = type.HasValue ? [("$type", (int)type.Value)] : [];

        return Query(sql, r => new Category
        {
            Id = r.GetString(0),
            Name = r.GetString(1),
            Type = (TransactionType)r.GetInt32(2),
            Description = GetNullableString(r, 3) ?? string.Empty
        }, null, parameters);
    }

    public void InsertCategory(Category c) => InsertCategoryCore(c, null);

    private void InsertCategoryCore(Category c, SqliteTransaction? tx) => Execute(
        "INSERT INTO categories (id, name, type, description) VALUES ($id, $name, $type, $desc);",
        tx,
        ("$id", c.Id),
        ("$name", c.Name),
        ("$type", (int)c.Type),
        ("$desc", c.Description));

    public void UpdateCategory(Category c) => Execute(
        "UPDATE categories SET name = $name, type = $type, description = $desc WHERE id = $id;",
        null,
        ("$name", c.Name),
        ("$type", (int)c.Type),
        ("$desc", c.Description),
        ("$id", c.Id));

    public bool DeleteCategory(string id, out string error)
    {
        int hasTx = ExecuteScalarInt(
            "SELECT EXISTS(SELECT 1 FROM transactions WHERE category_id = $id LIMIT 1);",
            null,
            ("$id", id));
        if (hasTx != 0)
        {
            error = "Không thể xóa danh mục đang có giao dịch liên kết.";
            return false;
        }

        Execute("DELETE FROM categories WHERE id = $id;", null, ("$id", id));
        error = string.Empty;
        return true;
    }
    #endregion

    private static DateTime ParseStoredDate(string raw, string rowId, string columnName, DateTime fallback, string exactFormat)
    {
        if (DateTime.TryParseExact(raw, exactFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var exact))
            return exact;
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var inv))
            return inv;
        if (DateTime.TryParse(raw, CultureInfo.CurrentCulture, DateTimeStyles.None, out var local))
            return local;

        Debug.WriteLine($"[SqliteDatabase] Could not parse {columnName} ('{raw}') for transaction '{rowId}'; falling back to {fallback:o}.");
        return fallback;
    }

    #region Transactions CRUD
    public List<Transaction> GetTransactions() => GetTransactions(null);

    private List<Transaction> GetTransactions(SqliteTransaction? tx) => Query(
        "SELECT id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at FROM transactions ORDER BY tx_date DESC, created_at DESC;",
        r =>
        {
            string id = r.GetString(0);
            string dateStr = GetNullableString(r, 1) ?? string.Empty;
            string createdStr = GetNullableString(r, 8) ?? string.Empty;
            DateTime createdAt = ParseStoredDate(createdStr, id, "created_at", DateTime.Now, "o");
            DateTime txDate = ParseStoredDate(dateStr, id, "tx_date", createdAt, "yyyy-MM-dd HH:mm:ss");

            return new Transaction
            {
                Id = id,
                TransactionDate = txDate,
                Amount = GetRoundedDecimal(r, 2),
                Type = (TransactionType)r.GetInt32(3),
                CategoryId = GetNullableString(r, 4),
                SourceAccountId = GetNullableString(r, 5),
                DestinationAccountId = GetNullableString(r, 6),
                Note = GetNullableString(r, 7) ?? string.Empty,
                CreatedAt = createdAt
            };
        },
        tx);

    public void InsertTransaction(Transaction t, bool recalculate = true)
    {
        if (recalculate)
        {
            RunInTransaction(tx =>
            {
                InsertTransactionCore(t, tx);
                RecalculateBalancesInternal(tx);
            });
        }
        else
        {
            InsertTransactionCore(t, null);
        }
    }

    private void InsertTransactionCore(Transaction t, SqliteTransaction? tx) => Execute(
        "INSERT INTO transactions (id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at) " +
        "VALUES ($id, $date, $amount, $type, $cat, $src, $dst, $note, $created);",
        tx,
        ("$id", t.Id),
        ("$date", t.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
        ("$amount", (double)t.Amount),
        ("$type", (int)t.Type),
        ("$cat", t.CategoryId),
        ("$src", t.SourceAccountId),
        ("$dst", t.DestinationAccountId),
        ("$note", t.Note),
        ("$created", t.CreatedAt.ToString("o", CultureInfo.InvariantCulture)));

    public void UpdateTransaction(Transaction t) => RunInTransaction(tx =>
    {
        Execute(
            "UPDATE transactions SET tx_date = $date, amount = $amount, type = $type, category_id = $cat, source_account_id = $src, dest_account_id = $dst, note = $note WHERE id = $id;",
            tx,
            ("$date", t.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
            ("$amount", (double)t.Amount),
            ("$type", (int)t.Type),
            ("$cat", t.CategoryId),
            ("$src", t.SourceAccountId),
            ("$dst", t.DestinationAccountId),
            ("$note", t.Note),
            ("$id", t.Id));
        RecalculateBalancesInternal(tx);
    });

    public void DeleteTransaction(string id) => RunInTransaction(tx =>
    {
        Execute("DELETE FROM transactions WHERE id = $id;", tx, ("$id", id));
        RecalculateBalancesInternal(tx);
    });

    public void RecalculateBalances(bool useTransaction = true)
    {
        if (useTransaction)
        {
            RunInTransaction(RecalculateBalancesInternal);
        }
        else
        {
            RecalculateBalancesInternal(null);
        }
    }

    private void RecalculateBalancesInternal(SqliteTransaction? tx)
    {
        var accounts = GetAccounts(tx).ToDictionary(a => a.Id);
        foreach (var a in accounts.Values)
        {
            a.CurrentBalance = a.InitialBalance;
        }

        var txs = GetTransactions(tx).OrderBy(t => t.TransactionDate).ThenBy(t => t.CreatedAt);
        foreach (var item in txs)
        {
            if (item.Type == TransactionType.Income && item.SourceAccountId != null && accounts.TryGetValue(item.SourceAccountId, out var accIn))
            {
                accIn.CurrentBalance += item.Amount;
            }
            else if (item.Type == TransactionType.Expense && item.SourceAccountId != null && accounts.TryGetValue(item.SourceAccountId, out var accOut))
            {
                accOut.CurrentBalance -= item.Amount;
            }
            else if (item.Type == TransactionType.Transfer)
            {
                if (item.SourceAccountId != null && accounts.TryGetValue(item.SourceAccountId, out var src))
                {
                    src.CurrentBalance -= item.Amount;
                }
                if (item.DestinationAccountId != null && accounts.TryGetValue(item.DestinationAccountId, out var dst))
                {
                    dst.CurrentBalance += item.Amount;
                }
            }
        }

        foreach (var a in accounts.Values)
        {
            Execute(
                "UPDATE accounts SET current_balance = $balance WHERE id = $id;",
                tx,
                ("$balance", (double)Math.Round(a.CurrentBalance, 2, MidpointRounding.AwayFromZero)),
                ("$id", a.Id));
        }
    }
    #endregion

    #region Backup & Restore
    public void BackupDatabase(string targetFilePath)
    {
        Close();
        try
        {
            if (!File.Exists(_dbPath))
            {
                throw new FileNotFoundException("Tập tin cơ sở dữ liệu gốc không tồn tại để sao lưu.");
            }
            File.Copy(_dbPath, targetFilePath, true);
        }
        finally
        {
            Open();
        }
    }

    public void RestoreDatabase(string sourceBackupPath) =>
        RestoreDatabaseCore(sourceBackupPath);

    internal void RestoreDatabaseCore(string sourceBackupPath, Action? beforeActivate = null)
    {
        if (!File.Exists(sourceBackupPath))
        {
            throw new FileNotFoundException("Tập tin sao lưu nguồn không tồn tại.");
        }

        string tempPath = _dbPath + ".restore-tmp";
        string backupPath = _dbPath + ".before-restore.bak";
        bool liveMovedToBackup = false;

        try
        {
            File.Copy(sourceBackupPath, tempPath, overwrite: true);
            ValidateDatabaseFile(tempPath);

            // Never allow a stale .before-restore.bak from a prior restore to overwrite live data on failure.
            if (File.Exists(backupPath))
            {
                File.Delete(backupPath);
            }

            Close();
            DeleteSidecarFiles(_dbPath);

            try
            {
                if (File.Exists(_dbPath))
                {
                    File.Move(_dbPath, backupPath, overwrite: true);
                    liveMovedToBackup = true;
                }

                beforeActivate?.Invoke();
                File.Move(tempPath, _dbPath, overwrite: true);

                Open();
                InitializeSchema();
                RecalculateBalances();
            }
            catch (Exception ex)
            {
                Close();
                DeleteSidecarFiles(_dbPath);

                if (liveMovedToBackup)
                {
                    try
                    {
                        File.Copy(backupPath, _dbPath, overwrite: true);
                        Open();
                    }
                    catch (Exception rollbackEx)
                    {
                        throw new InvalidOperationException(
                            $"Không thể phục hồi cơ sở dữ liệu ({ex.Message}). Bản sao lưu trước đó được lưu tại: {backupPath}",
                            rollbackEx);
                    }
                }
                else
                {
                    try
                    {
                        Open();
                    }
                    catch
                    {
                        // Original open may fail if DB path itself is inaccessible
                    }
                }

                throw new InvalidOperationException($"Không thể phục hồi cơ sở dữ liệu; đã khôi phục bản sao lưu an toàn trước đó: {ex.Message}", ex);
            }
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
            catch
            {
                // Ignore temp cleanup failures
            }
        }
    }

    private static void DeleteSidecarFiles(string dbPath)
    {
        string[] sidecars = [dbPath + "-journal", dbPath + "-wal", dbPath + "-shm"];
        foreach (string path in sidecars)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void ValidateDatabaseFile(string filePath)
    {
        if (new FileInfo(filePath).Length < 100)
        {
            throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.");
        }

        byte[] header = new byte[16];
        using (var fs = File.OpenRead(filePath))
        {
            if (fs.Read(header, 0, 16) < 16 || Encoding.ASCII.GetString(header) != "SQLite format 3\0")
            {
                throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.");
            }
        }

        var connStr = new SqliteConnectionStringBuilder
        {
            DataSource = filePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();

        using var tempConn = new SqliteConnection(connStr);
        try
        {
            tempConn.Open();

            using (var tableCmd = tempConn.CreateCommand())
            {
                tableCmd.CommandText = "SELECT COUNT(name) FROM sqlite_master WHERE type='table' AND name IN ('accounts', 'categories', 'transactions', 'settings');";
                if (Convert.ToInt32(tableCmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 4)
                {
                    throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.");
                }
            }

            using (var qcCmd = tempConn.CreateCommand())
            {
                qcCmd.CommandText = "PRAGMA quick_check;";
                using var reader = qcCmd.ExecuteReader();
                if (!reader.Read() || !string.Equals(reader.GetString(0), "ok", StringComparison.OrdinalIgnoreCase) || reader.Read())
                {
                    throw new InvalidOperationException("Tập tin sao lưu bị lỗi hoặc hỏng cấu trúc SQLite.");
                }
            }

            string[] schemaChecks =
            [
                "SELECT id, name, type, initial_balance, current_balance, currency, description FROM accounts LIMIT 0;",
                "SELECT id, name, type, description FROM categories LIMIT 0;",
                "SELECT id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at FROM transactions LIMIT 0;",
                "SELECT key, value FROM settings LIMIT 0;"
            ];
            foreach (string checkSql in schemaChecks)
            {
                using var checkCmd = tempConn.CreateCommand();
                checkCmd.CommandText = checkSql;
                using var _ = checkCmd.ExecuteReader();
            }
        }
        catch (SqliteException ex)
        {
            throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.", ex);
        }
    }
    #endregion

    #region Settings
    public string GetSetting(string key, string defaultValue = "")
    {
        var results = Query(
            "SELECT value FROM settings WHERE key = $key;",
            r => GetNullableString(r, 0),
            null,
            ("$key", key));
        return results.Count > 0 && results[0] != null ? results[0]! : defaultValue;
    }

    public void SetSetting(string key, string value) => Execute(
        "INSERT INTO settings (key, value) VALUES ($key, $val) ON CONFLICT(key) DO UPDATE SET value = excluded.value;",
        null,
        ("$key", key),
        ("$val", value));
    #endregion

    public void Dispose()
    {
        Close();
        GC.SuppressFinalize(this);
    }
}
