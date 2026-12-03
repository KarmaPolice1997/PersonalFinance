using System.Globalization;
using Microsoft.Data.Sqlite;

namespace AtomFinance.WinUI.Data;

public partial class SqliteDatabase : IDisposable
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
        SeedDefaultCategoriesIfNew();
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
