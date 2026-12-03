using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace AtomFinance.WinUI.Data;

public partial class SqliteDatabase
{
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
}
