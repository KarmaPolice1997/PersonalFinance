using AtomFinance.WinUI.Helpers;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class ErrorLogTests
{
    [Fact]
    public void LogToFile_WhenExceedingMaxBytes_RotatesToDotOld()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"atomfinance_log_{Guid.NewGuid():N}");
        string logPath = Path.Combine(tempDir, "error.log");
        string oldPath = logPath + ".old";

        try
        {
            ErrorLog.LogToFile(logPath, "First", new InvalidOperationException("Initial entry"), maxBytes: 200);
            Assert.True(File.Exists(logPath));
            Assert.False(File.Exists(oldPath));

            // Pad above threshold on next log call
            ErrorLog.LogToFile(logPath, "Second", new InvalidOperationException(new string('A', 250)), maxBytes: 200);
            Assert.False(File.Exists(oldPath));

            ErrorLog.LogToFile(logPath, "Third", new InvalidOperationException("After rotation"), maxBytes: 200);
            Assert.True(File.Exists(oldPath));
            Assert.True(File.Exists(logPath));

            string currentContent = File.ReadAllText(logPath);
            Assert.Contains("After rotation", currentContent, StringComparison.Ordinal);
            Assert.DoesNotContain("Initial entry", currentContent, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
