namespace AtomFinance.WinUI.Helpers;

/// <summary>
/// Thread-safe file logger writing application errors to %LocalAppData%\AtomFinance\logs\error.log.
/// </summary>
public static class ErrorLog
{
    private const long MaxLogBytes = 1_048_576;
    private static readonly object LockObj = new();

    public static string LogFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AtomFinance",
        "logs",
        "error.log");

    public static void Log(string context, Exception ex) =>
        LogToFile(LogFilePath, context, ex, MaxLogBytes);

    public static void LogToFile(string path, string context, Exception ex, long maxBytes = MaxLogBytes)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string entry = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] [{context}] {ex}{Environment.NewLine}{new string('-', 80)}{Environment.NewLine}";
            lock (LockObj)
            {
                if (File.Exists(path) && new FileInfo(path).Length >= maxBytes)
                {
                    File.Move(path, path + ".old", overwrite: true);
                }

                File.AppendAllText(path, entry);
            }
        }
        catch
        {
            // Never throw from the error logger itself
        }
    }
}
