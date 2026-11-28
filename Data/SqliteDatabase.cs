using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PersonalFinance.Models;

namespace PersonalFinance.Data;

public class SqliteDatabase : IDisposable
{
    private const string DllName = "winsqlite3.dll";
    private const int SQLITE_OK = 0;
    private const int SQLITE_ROW = 100;
    private const int SQLITE_DONE = 101;
    private const int SQLITE_OPEN_READONLY = 0x00000001;
    private static readonly IntPtr SQLITE_TRANSIENT = new IntPtr(-1);

    [DllImport(DllName, EntryPoint = "sqlite3_open16", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)] string filename, out IntPtr db);

    [DllImport(DllName, EntryPoint = "sqlite3_open_v2", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_open_v2(byte[] filenameUtf8, out IntPtr db, int flags, IntPtr zVfs);

    [DllImport(DllName, EntryPoint = "sqlite3_close", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_close(IntPtr db);

    [DllImport(DllName, EntryPoint = "sqlite3_exec", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr arg, out IntPtr errMsg);

    [DllImport(DllName, EntryPoint = "sqlite3_prepare16_v2", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_prepare16_v2(IntPtr db, [MarshalAs(UnmanagedType.LPWStr)] string zSql, int nByte, out IntPtr ppStmt, IntPtr pzTail);

    [DllImport(DllName, EntryPoint = "sqlite3_step", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_step(IntPtr pStmt);

    [DllImport(DllName, EntryPoint = "sqlite3_finalize", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_finalize(IntPtr pStmt);

    [DllImport(DllName, EntryPoint = "sqlite3_bind_text16", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_bind_text16(IntPtr pStmt, int index, [MarshalAs(UnmanagedType.LPWStr)] string val, int nByte, IntPtr destructor);

    [DllImport(DllName, EntryPoint = "sqlite3_bind_double", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_bind_double(IntPtr pStmt, int index, double val);

    [DllImport(DllName, EntryPoint = "sqlite3_bind_int", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_bind_int(IntPtr pStmt, int index, int val);

    [DllImport(DllName, EntryPoint = "sqlite3_bind_null", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_bind_null(IntPtr pStmt, int index);

    [DllImport(DllName, EntryPoint = "sqlite3_column_text16", CallingConvention = CallingConvention.Winapi)]
    private static extern IntPtr sqlite3_column_text16(IntPtr pStmt, int col);

    [DllImport(DllName, EntryPoint = "sqlite3_column_double", CallingConvention = CallingConvention.Winapi)]
    private static extern double sqlite3_column_double(IntPtr pStmt, int col);

    [DllImport(DllName, EntryPoint = "sqlite3_column_int", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_column_int(IntPtr pStmt, int col);

    [DllImport(DllName, EntryPoint = "sqlite3_errmsg16", CallingConvention = CallingConvention.Winapi)]
    private static extern IntPtr sqlite3_errmsg16(IntPtr db);

    [DllImport(DllName, EntryPoint = "sqlite3_free", CallingConvention = CallingConvention.Winapi)]
    private static extern void sqlite3_free(IntPtr ptr);

    [DllImport(DllName, EntryPoint = "sqlite3_changes", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_changes(IntPtr db);

    private IntPtr _db = IntPtr.Zero;
    private readonly string _dbPath;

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

        Open();
        InitializeSchema();
        SeedIfEmpty();
    }

    private void Open()
    {
        if (_db != IntPtr.Zero) return;
        int rc = sqlite3_open16(_dbPath, out _db);
        if (rc != SQLITE_OK)
        {
            string message = _db != IntPtr.Zero
                ? GetLastErrorMessage()
                : $"Mã lỗi SQLite {rc}";
            if (_db != IntPtr.Zero)
            {
                sqlite3_close(_db);
                _db = IntPtr.Zero;
            }
            throw new InvalidOperationException($"Khong the mo co so du lieu SQLite: {message}");
        }
    }

    public void Close()
    {
        if (_db != IntPtr.Zero)
        {
            sqlite3_close(_db);
            _db = IntPtr.Zero;
        }
    }

    private string GetLastErrorMessage()
    {
        if (_db == IntPtr.Zero) return "Co so du lieu chua duoc khoi tao.";
        var ptr = sqlite3_errmsg16(_db);
        return Marshal.PtrToStringUni(ptr) ?? "Loi khong xac dinh";
    }

    private void BindText(IntPtr stmt, int index, string? value)
    {
        int rc = value is null
            ? sqlite3_bind_null(stmt, index)
            : sqlite3_bind_text16(stmt, index, value, -1, SQLITE_TRANSIENT);
        if (rc != SQLITE_OK)
        {
            throw new InvalidOperationException($"Lỗi gán tham số văn bản tại vị trí {index} (mã {rc}): {GetLastErrorMessage()}");
        }
    }

    private void BindInt(IntPtr stmt, int index, int value)
    {
        int rc = sqlite3_bind_int(stmt, index, value);
        if (rc != SQLITE_OK)
        {
            throw new InvalidOperationException($"Lỗi gán tham số số nguyên tại vị trí {index} (mã {rc}): {GetLastErrorMessage()}");
        }
    }

    private void BindDouble(IntPtr stmt, int index, double value)
    {
        int rc = sqlite3_bind_double(stmt, index, value);
        if (rc != SQLITE_OK)
        {
            throw new InvalidOperationException($"Lỗi gán tham số số thực tại vị trí {index} (mã {rc}): {GetLastErrorMessage()}");
        }
    }

    private void StepOrThrow(IntPtr stmt)
    {
        int rc = sqlite3_step(stmt);
        if (rc != SQLITE_DONE && rc != SQLITE_ROW)
        {
            throw new InvalidOperationException($"Lỗi thực thi SQLite (mã {rc}): {GetLastErrorMessage()}");
        }
    }

    public int ExecuteScalarInt(string sql)
    {
        Open();
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK)
        {
            throw new InvalidOperationException($"Lỗi chuẩn bị truy vấn SQL (mã {rc}): {GetLastErrorMessage()}");
        }

        try
        {
            int stepRc = sqlite3_step(stmt);
            if (stepRc == SQLITE_ROW)
            {
                return sqlite3_column_int(stmt, 0);
            }
            if (stepRc == SQLITE_DONE)
            {
                return 0;
            }
            throw new InvalidOperationException($"Lỗi thực thi SQLite (mã {stepRc}): {GetLastErrorMessage()}");
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    public void ExecuteNonQuery(string sql)
    {
        Open();
        byte[] utf8 = Encoding.UTF8.GetBytes(sql + "\0");
        int rc = sqlite3_exec(_db, utf8, IntPtr.Zero, IntPtr.Zero, out var errMsgPtr);
        try
        {
            if (rc != SQLITE_OK)
            {
                string err = errMsgPtr != IntPtr.Zero ? Marshal.PtrToStringAnsi(errMsgPtr) ?? "Loi SQL" : GetLastErrorMessage();
                throw new InvalidOperationException($"Loi thuc thi SQL: {err}\nQuery: {sql}");
            }
        }
        finally
        {
            if (errMsgPtr != IntPtr.Zero)
            {
                sqlite3_free(errMsgPtr);
            }
        }
    }

    private void InitializeSchema()
    {
        string ddl = @"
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
            );

            CREATE TABLE IF NOT EXISTS bills (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                amount REAL NOT NULL,
                due_date TEXT NOT NULL,
                anchor_day INTEGER NOT NULL,
                recurrence INTEGER NOT NULL,
                remind_days INTEGER NOT NULL,
                category_id TEXT,
                account_id TEXT,
                note TEXT,
                is_paid INTEGER NOT NULL,
                last_paid_date TEXT,
                created_at TEXT NOT NULL
            );
        ";
        ExecuteNonQuery(ddl);
    }

    private void SeedIfEmpty()
    {
        int version = ExecuteScalarInt("PRAGMA user_version;");
        if (version >= 1) return;

        bool hasExistingData =
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM accounts LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM categories LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM transactions LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM settings LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM bills LIMIT 1);") != 0;

        if (hasExistingData)
        {
            ExecuteNonQuery("PRAGMA user_version = 1;");
            return;
        }

        ExecuteNonQuery("BEGIN TRANSACTION;");
        try
        {
            // Seed default accounts
            InsertAccount(new Account { Id = "acc_cash", Name = "Ví tiền mặt", Type = AccountType.Cash, InitialBalance = 3000000, CurrentBalance = 3000000, Description = "Tiêu dùng hằng ngày" });
            InsertAccount(new Account { Id = "acc_bank", Name = "Ngân hàng Vietcombank", Type = AccountType.Bank, InitialBalance = 25000000, CurrentBalance = 25000000, Description = "Nhận lương & Thanh toán" });
            InsertAccount(new Account { Id = "acc_momo", Name = "Ví MoMo", Type = AccountType.EWallet, InitialBalance = 1500000, CurrentBalance = 1500000, Description = "Thanh toán hoá đơn" });
            InsertAccount(new Account { Id = "acc_save", Name = "Sổ tiết kiệm", Type = AccountType.Savings, InitialBalance = 50000000, CurrentBalance = 50000000, Description = "Quỹ dự phòng dài hạn" });

            // Seed default categories
            InsertCategory(new Category { Id = "cat_food", Name = "Ăn uống & Cà phê", Type = TransactionType.Expense, Description = "Bữa ăn, tiệc tùng, cà phê" });
            InsertCategory(new Category { Id = "cat_rent", Name = "Tiền nhà & Điện nước", Type = TransactionType.Expense, Description = "Sinh hoạt phí cố định" });
            InsertCategory(new Category { Id = "cat_trans", Name = "Xăng xe & Đi lại", Type = TransactionType.Expense, Description = "Bảo dưỡng, đổ xăng, xe công nghệ" });
            InsertCategory(new Category { Id = "cat_shop", Name = "Mua sắm cá nhân", Type = TransactionType.Expense, Description = "Quần áo, đồ dùng gia đình" });
            InsertCategory(new Category { Id = "cat_health", Name = "Y tế & Sức khỏe", Type = TransactionType.Expense, Description = "Thuốc men, khám sức khỏe" });

            InsertCategory(new Category { Id = "cat_salary", Name = "Lương hàng tháng", Type = TransactionType.Income, Description = "Thu nhập chính" });
            InsertCategory(new Category { Id = "cat_bonus", Name = "Thưởng & Dự án", Type = TransactionType.Income, Description = "Thu nhập ngoài giờ" });
            InsertCategory(new Category { Id = "cat_invest", Name = "Lãi suất & Đầu tư", Type = TransactionType.Income, Description = "Cổ tức, lãi ngân hàng" });

            // Seed transactions
            DateTime today = DateTime.Today;
            InsertTransaction(new Transaction { Id = "tx_1", TransactionDate = today.AddDays(-5), Amount = 20000000, Type = TransactionType.Income, CategoryId = "cat_salary", SourceAccountId = "acc_bank", Note = "Lương công ty" }, recalculate: false);
            InsertTransaction(new Transaction { Id = "tx_2", TransactionDate = today.AddDays(-4), Amount = 4500000, Type = TransactionType.Expense, CategoryId = "cat_rent", SourceAccountId = "acc_bank", Note = "Tiền nhà tháng" }, recalculate: false);
            InsertTransaction(new Transaction { Id = "tx_3", TransactionDate = today.AddDays(-3), Amount = 1000000, Type = TransactionType.Transfer, SourceAccountId = "acc_bank", DestinationAccountId = "acc_cash", Note = "Rút tiền mặt chi tiêu" }, recalculate: false);
            InsertTransaction(new Transaction { Id = "tx_4", TransactionDate = today.AddDays(-2), Amount = 250000, Type = TransactionType.Expense, CategoryId = "cat_food", SourceAccountId = "acc_cash", Note = "Ăn trưa bạn bè" }, recalculate: false);
            InsertTransaction(new Transaction { Id = "tx_5", TransactionDate = today.AddDays(-1), Amount = 80000, Type = TransactionType.Expense, CategoryId = "cat_trans", SourceAccountId = "acc_cash", Note = "Đổ xăng xe máy" }, recalculate: false);

            RecalculateBalances(useTransaction: false);
            ExecuteNonQuery("PRAGMA user_version = 1;");
            ExecuteNonQuery("COMMIT;");
        }
        catch
        {
            try
            {
                ExecuteNonQuery("ROLLBACK;");
            }
            catch
            {
                // Ignore rollback failure when no active transaction remains
            }
            throw;
        }
    }

    #region Accounts CRUD
    public List<Account> GetAccounts()
    {
        Open();
        var list = new List<Account>();
        string sql = "SELECT id, name, type, initial_balance, current_balance, currency, description FROM accounts ORDER BY name;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) return list;

        try
        {
            while (sqlite3_step(stmt) == SQLITE_ROW)
            {
                list.Add(new Account
                {
                    Id = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0)) ?? "",
                    Name = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 1)) ?? "",
                    Type = (AccountType)sqlite3_column_int(stmt, 2),
                    InitialBalance = Math.Round((decimal)sqlite3_column_double(stmt, 3), 2, MidpointRounding.AwayFromZero),
                    CurrentBalance = Math.Round((decimal)sqlite3_column_double(stmt, 4), 2, MidpointRounding.AwayFromZero),
                    Currency = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 5)) ?? "VND",
                    Description = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 6)) ?? ""
                });
            }
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
        return list;
    }

    public void InsertAccount(Account a)
    {
        Open();
        string sql = "INSERT INTO accounts (id, name, type, initial_balance, current_balance, currency, description) VALUES (?, ?, ?, ?, ?, ?, ?);";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, a.Id);
            BindText(stmt, 2, a.Name);
            BindInt(stmt, 3, (int)a.Type);
            BindDouble(stmt, 4, (double)a.InitialBalance);
            BindDouble(stmt, 5, (double)a.CurrentBalance);
            BindText(stmt, 6, a.Currency);
            BindText(stmt, 7, a.Description);
            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    public void UpdateAccount(Account a)
    {
        Open();
        string sql = "UPDATE accounts SET name = ?, type = ?, initial_balance = ?, currency = ?, description = ? WHERE id = ?;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, a.Name);
            BindInt(stmt, 2, (int)a.Type);
            BindDouble(stmt, 3, (double)a.InitialBalance);
            BindText(stmt, 4, a.Currency);
            BindText(stmt, 5, a.Description);
            BindText(stmt, 6, a.Id);
            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    public bool DeleteAccount(string id, out string error)
    {
        Open();
        // Check if transactions exist using lightweight LIMIT 1 query
        const string checkSql = "SELECT 1 FROM transactions WHERE source_account_id = ? OR dest_account_id = ? LIMIT 1;";
        int checkRc = sqlite3_prepare16_v2(_db, checkSql, -1, out var checkStmt, IntPtr.Zero);
        if (checkRc != SQLITE_OK)
        {
            error = GetLastErrorMessage();
            return false;
        }

        try
        {
            BindText(checkStmt, 1, id);
            BindText(checkStmt, 2, id);
            if (sqlite3_step(checkStmt) == SQLITE_ROW)
            {
                error = "Không thể xóa tài khoản/ví đang có giao dịch phát sinh. Hãy xóa các giao dịch liên quan trước.";
                return false;
            }
        }
        finally
        {
            sqlite3_finalize(checkStmt);
        }

        string sql = "DELETE FROM accounts WHERE id = ?;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK)
        {
            error = GetLastErrorMessage();
            return false;
        }

        try
        {
            BindText(stmt, 1, id);
            StepOrThrow(stmt);
            error = string.Empty;
            return true;
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }
    #endregion

    #region Categories CRUD
    public List<Category> GetCategories(TransactionType? type = null)
    {
        Open();
        var list = new List<Category>();
        string sql = type.HasValue
            ? "SELECT id, name, type, description FROM categories WHERE type = ? ORDER BY name;"
            : "SELECT id, name, type, description FROM categories ORDER BY name;";

        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) return list;

        try
        {
            if (type.HasValue)
            {
                BindInt(stmt, 1, (int)type.Value);
            }

            while (sqlite3_step(stmt) == SQLITE_ROW)
            {
                list.Add(new Category
                {
                    Id = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0)) ?? "",
                    Name = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 1)) ?? "",
                    Type = (TransactionType)sqlite3_column_int(stmt, 2),
                    Description = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 3)) ?? ""
                });
            }
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
        return list;
    }

    public void InsertCategory(Category c)
    {
        Open();
        string sql = "INSERT INTO categories (id, name, type, description) VALUES (?, ?, ?, ?);";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, c.Id);
            BindText(stmt, 2, c.Name);
            BindInt(stmt, 3, (int)c.Type);
            BindText(stmt, 4, c.Description);
            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    public void UpdateCategory(Category c)
    {
        Open();
        string sql = "UPDATE categories SET name = ?, type = ?, description = ? WHERE id = ?;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, c.Name);
            BindInt(stmt, 2, (int)c.Type);
            BindText(stmt, 3, c.Description);
            BindText(stmt, 4, c.Id);
            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    public bool DeleteCategory(string id, out string error)
    {
        Open();
        const string checkSql = "SELECT 1 FROM transactions WHERE category_id = ? LIMIT 1;";
        int checkRc = sqlite3_prepare16_v2(_db, checkSql, -1, out var checkStmt, IntPtr.Zero);
        if (checkRc != SQLITE_OK)
        {
            error = GetLastErrorMessage();
            return false;
        }

        try
        {
            BindText(checkStmt, 1, id);
            if (sqlite3_step(checkStmt) == SQLITE_ROW)
            {
                error = "Không thể xóa danh mục đang có giao dịch liên kết.";
                return false;
            }
        }
        finally
        {
            sqlite3_finalize(checkStmt);
        }

        string sql = "DELETE FROM categories WHERE id = ?;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK)
        {
            error = GetLastErrorMessage();
            return false;
        }

        try
        {
            BindText(stmt, 1, id);
            StepOrThrow(stmt);
            error = string.Empty;
            return true;
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }
    #endregion

    private static DateTime ParseStoredDate(string raw, string rowId, string columnName, DateTime fallback, string exactFormat)
    {
        if (DateTime.TryParseExact(raw, exactFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var exact))
        {
            return exact;
        }
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var inv))
        {
            return inv;
        }
        if (DateTime.TryParse(raw, CultureInfo.CurrentCulture, DateTimeStyles.None, out var local))
        {
            return local;
        }

        Debug.WriteLine($"[SqliteDatabase] Could not parse {columnName} ('{raw}') for transaction '{rowId}'; falling back to {fallback:o}.");
        return fallback;
    }

    #region Transactions CRUD
    public List<Transaction> GetTransactions()
    {
        Open();
        var list = new List<Transaction>();
        string sql = "SELECT id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at FROM transactions ORDER BY tx_date DESC, created_at DESC;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) return list;

        try
        {
            while (sqlite3_step(stmt) == SQLITE_ROW)
            {
                string id = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0)) ?? "";
                string dateStr = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 1)) ?? "";
                string createdStr = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 8)) ?? "";

                DateTime createdAt = ParseStoredDate(createdStr, id, "created_at", DateTime.Now, "o");
                DateTime txDate = ParseStoredDate(dateStr, id, "tx_date", createdAt, "yyyy-MM-dd HH:mm:ss");

                list.Add(new Transaction
                {
                    Id = id,
                    TransactionDate = txDate,
                    Amount = Math.Round((decimal)sqlite3_column_double(stmt, 2), 2, MidpointRounding.AwayFromZero),
                    Type = (TransactionType)sqlite3_column_int(stmt, 3),
                    CategoryId = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 4)),
                    SourceAccountId = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 5)),
                    DestinationAccountId = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 6)),
                    Note = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 7)) ?? "",
                    CreatedAt = createdAt
                });
            }
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
        return list;
    }

    public void InsertTransaction(Transaction t, bool recalculate = true)
    {
        Open();
        string sql = "INSERT INTO transactions (id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?);";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, t.Id);
            BindText(stmt, 2, t.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            BindDouble(stmt, 3, (double)t.Amount);
            BindInt(stmt, 4, (int)t.Type);
            BindText(stmt, 5, t.CategoryId);
            BindText(stmt, 6, t.SourceAccountId);
            BindText(stmt, 7, t.DestinationAccountId);
            BindText(stmt, 8, t.Note);
            BindText(stmt, 9, t.CreatedAt.ToString("o", CultureInfo.InvariantCulture));

            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }

        if (recalculate)
        {
            RecalculateBalances();
        }
    }

    public void UpdateTransaction(Transaction t)
    {
        Open();
        string sql = "UPDATE transactions SET tx_date = ?, amount = ?, type = ?, category_id = ?, source_account_id = ?, dest_account_id = ?, note = ? WHERE id = ?;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, t.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            BindDouble(stmt, 2, (double)t.Amount);
            BindInt(stmt, 3, (int)t.Type);
            BindText(stmt, 4, t.CategoryId);
            BindText(stmt, 5, t.SourceAccountId);
            BindText(stmt, 6, t.DestinationAccountId);
            BindText(stmt, 7, t.Note);
            BindText(stmt, 8, t.Id);

            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }

        RecalculateBalances();
    }

    public void DeleteTransaction(string id)
    {
        Open();
        string sql = "DELETE FROM transactions WHERE id = ?;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, id);
            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }

        RecalculateBalances();
    }

    public void RecalculateBalances(bool useTransaction = true)
    {
        Open();
        var accounts = GetAccounts().ToDictionary(a => a.Id);
        foreach (var a in accounts.Values)
        {
            a.CurrentBalance = a.InitialBalance;
        }

        var txs = GetTransactions().OrderBy(t => t.TransactionDate).ThenBy(t => t.CreatedAt);
        foreach (var tx in txs)
        {
            if (tx.Type == TransactionType.Income && tx.SourceAccountId != null && accounts.TryGetValue(tx.SourceAccountId, out var accIn))
            {
                accIn.CurrentBalance += tx.Amount;
            }
            else if (tx.Type == TransactionType.Expense && tx.SourceAccountId != null && accounts.TryGetValue(tx.SourceAccountId, out var accOut))
            {
                accOut.CurrentBalance -= tx.Amount;
            }
            else if (tx.Type == TransactionType.Transfer)
            {
                if (tx.SourceAccountId != null && accounts.TryGetValue(tx.SourceAccountId, out var src))
                {
                    src.CurrentBalance -= tx.Amount;
                }
                if (tx.DestinationAccountId != null && accounts.TryGetValue(tx.DestinationAccountId, out var dst))
                {
                    dst.CurrentBalance += tx.Amount;
                }
            }
        }

        if (useTransaction)
        {
            ExecuteNonQuery("BEGIN TRANSACTION;");
        }
        try
        {
            foreach (var a in accounts.Values)
            {
                string sql = "UPDATE accounts SET current_balance = ? WHERE id = ?;";
                int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
                if (rc == SQLITE_OK)
                {
                    try
                    {
                        BindDouble(stmt, 1, (double)Math.Round(a.CurrentBalance, 2, MidpointRounding.AwayFromZero));
                        BindText(stmt, 2, a.Id);
                        StepOrThrow(stmt);
                    }
                    finally
                    {
                        sqlite3_finalize(stmt);
                    }
                }
                else
                {
                    throw new InvalidOperationException(GetLastErrorMessage());
                }
            }
            if (useTransaction)
            {
                ExecuteNonQuery("COMMIT;");
            }
        }
        catch
        {
            if (useTransaction)
            {
                ExecuteNonQuery("ROLLBACK;");
            }
            throw;
        }
    }
    #endregion

    #region Backup & Restore
    public void BackupDatabase(string targetFilePath)
    {
        Close();
        try
        {
            if (File.Exists(_dbPath))
            {
                File.Copy(_dbPath, targetFilePath, true);
            }
            else
            {
                throw new FileNotFoundException("Tập tin cơ sở dữ liệu gốc không tồn tại để sao lưu.");
            }
        }
        finally
        {
            Open();
        }
    }

    public void RestoreDatabase(string sourceBackupPath)
    {
        if (!File.Exists(sourceBackupPath))
        {
            throw new FileNotFoundException("Tập tin sao lưu nguồn không tồn tại.");
        }

        string tempPath = _dbPath + ".restore-tmp";
        string backupPath = _dbPath + ".before-restore.bak";

        try
        {
            File.Copy(sourceBackupPath, tempPath, overwrite: true);
            ValidateDatabaseFile(tempPath);

            Close();
            DeleteSidecarFiles(_dbPath);

            if (File.Exists(_dbPath))
            {
                File.Replace(tempPath, _dbPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, _dbPath);
            }

            try
            {
                Open();
                InitializeSchema();
                SeedIfEmpty();
                RecalculateBalances();
            }
            catch (Exception ex)
            {
                Close();
                DeleteSidecarFiles(_dbPath);
                if (File.Exists(backupPath))
                {
                    File.Copy(backupPath, _dbPath, overwrite: true);
                }
                Open();
                throw new InvalidOperationException($"Không thể phục hồi cơ sở dữ liệu; đã khôi phục bản sao lưu an toàn trước đó: {ex.Message}", ex);
            }
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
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
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static void ValidateDatabaseFile(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length < 100)
        {
            throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.");
        }

        byte[] header = new byte[16];
        using (var fs = File.OpenRead(filePath))
        {
            int read = fs.Read(header, 0, 16);
            if (read < 16 || Encoding.ASCII.GetString(header) != "SQLite format 3\0")
            {
                throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.");
            }
        }

        IntPtr tempDb = IntPtr.Zero;
        try
        {
            byte[] utf8Path = Encoding.UTF8.GetBytes(filePath + "\0");
            int rc = sqlite3_open_v2(utf8Path, out tempDb, SQLITE_OPEN_READONLY, IntPtr.Zero);
            if (rc != SQLITE_OK || tempDb == IntPtr.Zero)
            {
                throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.");
            }

            const string sql = "SELECT COUNT(name) FROM sqlite_master WHERE type='table' AND name IN ('accounts', 'categories', 'transactions', 'settings');";
            if (sqlite3_prepare16_v2(tempDb, sql, -1, out var stmt, IntPtr.Zero) != SQLITE_OK)
            {
                throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.");
            }

            try
            {
                if (sqlite3_step(stmt) != SQLITE_ROW || sqlite3_column_int(stmt, 0) != 4)
                {
                    throw new InvalidOperationException("Tập tin sao lưu không phải là cơ sở dữ liệu Atom Finance hợp lệ.");
                }
            }
            finally
            {
                sqlite3_finalize(stmt);
            }

            const string quickCheckSql = "PRAGMA quick_check;";
            if (sqlite3_prepare16_v2(tempDb, quickCheckSql, -1, out var qcStmt, IntPtr.Zero) != SQLITE_OK)
            {
                throw new InvalidOperationException("Tập tin sao lưu không vượt qua kiểm tra toàn vẹn SQLite.");
            }

            try
            {
                if (sqlite3_step(qcStmt) != SQLITE_ROW)
                {
                    throw new InvalidOperationException("Tập tin sao lưu không vượt qua kiểm tra toàn vẹn SQLite.");
                }

                string? result = Marshal.PtrToStringUni(sqlite3_column_text16(qcStmt, 0));
                if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase) || sqlite3_step(qcStmt) != SQLITE_DONE)
                {
                    throw new InvalidOperationException("Tập tin sao lưu bị lỗi hoặc hỏng cấu trúc SQLite.");
                }
            }
            finally
            {
                sqlite3_finalize(qcStmt);
            }
        }
        finally
        {
            if (tempDb != IntPtr.Zero)
            {
                sqlite3_close(tempDb);
            }
        }
    }
    #endregion

    #region Settings
    public string GetSetting(string key, string defaultValue = "")
    {
        Open();
        string sql = "SELECT value FROM settings WHERE key = ?;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) return defaultValue;

        try
        {
            BindText(stmt, 1, key);
            if (sqlite3_step(stmt) == SQLITE_ROW)
            {
                return Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0)) ?? defaultValue;
            }
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
        return defaultValue;
    }

    public void SetSetting(string key, string value)
    {
        Open();
        string sql = "INSERT INTO settings (key, value) VALUES (?, ?) ON CONFLICT(key) DO UPDATE SET value = excluded.value;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, key);
            BindText(stmt, 2, value);
            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }
    #endregion

    #region Bills CRUD
    public List<Bill> GetBills()
    {
        Open();
        var list = new List<Bill>();
        const string sql = @"
            SELECT id, name, amount, due_date, anchor_day, recurrence, remind_days,
                   category_id, account_id, note, is_paid, last_paid_date, created_at
            FROM bills;";

        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK)
        {
            throw new InvalidOperationException($"Lỗi chuẩn bị truy vấn danh sách khoản cần trả (mã {rc}): {GetLastErrorMessage()}");
        }

        try
        {
            int stepRc;
            while ((stepRc = sqlite3_step(stmt)) == SQLITE_ROW)
            {
                string id = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0)) ?? "";
                string dueDateStr = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 3)) ?? "";
                string? lastPaidStr = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 11));
                string createdStr = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 12)) ?? "";

                DateTime createdAt = ParseStoredDate(createdStr, id, "bills.created_at", DateTime.Now, "o");
                DateTime dueDate = ParseStoredDate(dueDateStr, id, "bills.due_date", createdAt.Date, "yyyy-MM-dd").Date;
                DateTime? lastPaidDate = string.IsNullOrWhiteSpace(lastPaidStr)
                    ? null
                    : ParseStoredDate(lastPaidStr, id, "bills.last_paid_date", dueDate, "yyyy-MM-dd").Date;

                list.Add(new Bill
                {
                    Id = id,
                    Name = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 1)) ?? "",
                    Amount = Math.Round((decimal)sqlite3_column_double(stmt, 2), 2, MidpointRounding.AwayFromZero),
                    DueDate = dueDate,
                    AnchorDay = sqlite3_column_int(stmt, 4),
                    Recurrence = (BillRecurrence)sqlite3_column_int(stmt, 5),
                    RemindDaysBefore = sqlite3_column_int(stmt, 6),
                    CategoryId = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 7)),
                    AccountId = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 8)),
                    Note = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 9)) ?? "",
                    IsPaid = sqlite3_column_int(stmt, 10) != 0,
                    LastPaidDate = lastPaidDate,
                    CreatedAt = createdAt
                });
            }

            if (stepRc != SQLITE_DONE)
            {
                throw new InvalidOperationException($"Lỗi đọc danh sách khoản cần trả (mã {stepRc}): {GetLastErrorMessage()}");
            }
        }
        finally
        {
            sqlite3_finalize(stmt);
        }

        return list;
    }

    public void InsertBill(Bill b)
    {
        Open();
        const string sql = @"
            INSERT INTO bills (
                id, name, amount, due_date, anchor_day, recurrence, remind_days,
                category_id, account_id, note, is_paid, last_paid_date, created_at
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?);";

        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, b.Id);
            BindText(stmt, 2, b.Name);
            BindDouble(stmt, 3, (double)b.Amount);
            BindText(stmt, 4, b.DueDate.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            BindInt(stmt, 5, b.AnchorDay);
            BindInt(stmt, 6, (int)b.Recurrence);
            BindInt(stmt, 7, b.RemindDaysBefore);
            BindText(stmt, 8, b.CategoryId);
            BindText(stmt, 9, b.AccountId);
            BindText(stmt, 10, b.Note);
            BindInt(stmt, 11, b.IsPaid ? 1 : 0);
            BindText(stmt, 12, b.LastPaidDate?.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            BindText(stmt, 13, b.CreatedAt.ToString("o", CultureInfo.InvariantCulture));
            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    public void UpdateBill(Bill b)
    {
        Open();
        const string sql = @"
            UPDATE bills
            SET name = ?, amount = ?, due_date = ?, anchor_day = ?, recurrence = ?, remind_days = ?,
                category_id = ?, account_id = ?, note = ?, is_paid = ?, last_paid_date = ?
            WHERE id = ?;";

        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, b.Name);
            BindDouble(stmt, 2, (double)b.Amount);
            BindText(stmt, 3, b.DueDate.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            BindInt(stmt, 4, b.AnchorDay);
            BindInt(stmt, 5, (int)b.Recurrence);
            BindInt(stmt, 6, b.RemindDaysBefore);
            BindText(stmt, 7, b.CategoryId);
            BindText(stmt, 8, b.AccountId);
            BindText(stmt, 9, b.Note);
            BindInt(stmt, 10, b.IsPaid ? 1 : 0);
            BindText(stmt, 11, b.LastPaidDate?.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            BindText(stmt, 12, b.Id);
            StepOrThrow(stmt);

            if (sqlite3_changes(_db) == 0)
            {
                throw new InvalidOperationException($"Không tìm thấy khoản cần trả với mã '{b.Id}'.");
            }
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    public void DeleteBill(string id)
    {
        Open();
        const string sql = "DELETE FROM bills WHERE id = ?;";
        int rc = sqlite3_prepare16_v2(_db, sql, -1, out var stmt, IntPtr.Zero);
        if (rc != SQLITE_OK) throw new InvalidOperationException(GetLastErrorMessage());

        try
        {
            BindText(stmt, 1, id);
            StepOrThrow(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    public void PayBill(Bill updated, Transaction? expense)
    {
        Open();
        ExecuteNonQuery("BEGIN IMMEDIATE;");
        try
        {
            if (expense != null)
            {
                InsertTransaction(expense, recalculate: false);
            }

            UpdateBill(updated);

            if (expense != null)
            {
                RecalculateBalances(useTransaction: false);
            }

            ExecuteNonQuery("COMMIT;");
        }
        catch
        {
            try
            {
                ExecuteNonQuery("ROLLBACK;");
            }
            catch
            {
                // Ignore rollback failure when no active transaction remains
            }
            throw;
        }
    }
    #endregion

    public void Dispose()
    {
        Close();
        GC.SuppressFinalize(this);
    }
}
