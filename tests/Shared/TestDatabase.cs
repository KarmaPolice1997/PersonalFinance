using AtomFinance.WinUI.Data;
using AtomFinance.WinUI.Services;

namespace PersonalFinance.Tests.Shared;

/// <summary>
/// Creates an isolated temporary SQLite database and FinanceService for a test,
/// cleaning up the database and sidecar files on disposal.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    public string DatabasePath { get; }
    public SqliteDatabase Db { get; }
    public FinanceService Service { get; }

    public TestDatabase(bool seedDemoData = false)
    {
        DatabasePath = Path.Combine(Path.GetTempPath(), $"atomfinance_test_{Guid.NewGuid():N}.db");
        Db = new SqliteDatabase(DatabasePath);
        Service = new FinanceService(Db);

        if (seedDemoData)
        {
            SeedDemoData();
        }
    }

    public void SeedDemoData()
    {
        string seedSqlPath = Path.Combine(AppContext.BaseDirectory, "scripts", "seed-demo.sql");
        string sql = File.ReadAllText(seedSqlPath);
        Db.ExecuteNonQuery(sql);
        Db.RecalculateBalances();
    }

    public void Dispose()
    {
        try
        {
            Db.Dispose();
        }
        catch
        {
            // Best-effort cleanup
        }

        string[] filesToDelete =
        [
            DatabasePath,
            DatabasePath + "-journal",
            DatabasePath + "-wal",
            DatabasePath + "-shm",
            DatabasePath + ".before-restore.bak",
            DatabasePath + ".restore-tmp"
        ];

        foreach (string path in filesToDelete)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignore file-lock errors during temp cleanup
            }
        }
    }
}
