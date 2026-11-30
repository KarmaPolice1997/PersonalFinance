using AtomFinance.WinUI.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class ErrorLogTests
{
    [TestMethod]
    public void LogToFile_WhenExceedingMaxBytes_RotatesToDotOld()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"atomfinance_log_{Guid.NewGuid():N}");
        string logPath = Path.Combine(tempDir, "error.log");
        string oldPath = logPath + ".old";

        try
        {
            ErrorLog.LogToFile(logPath, "First", new InvalidOperationException("Initial entry"), maxBytes: 200);
            Assert.IsTrue(File.Exists(logPath));
            Assert.IsFalse(File.Exists(oldPath));

            // Pad above threshold on next log call
            ErrorLog.LogToFile(logPath, "Second", new InvalidOperationException(new string('A', 250)), maxBytes: 200);
            Assert.IsFalse(File.Exists(oldPath));

            ErrorLog.LogToFile(logPath, "Third", new InvalidOperationException("After rotation"), maxBytes: 200);
            Assert.IsTrue(File.Exists(oldPath));
            Assert.IsTrue(File.Exists(logPath));

            string currentContent = File.ReadAllText(logPath);
            StringAssert.Contains(currentContent, "After rotation");
            Assert.IsFalse(currentContent.Contains("Initial entry", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
