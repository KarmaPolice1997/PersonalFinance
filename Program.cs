using AtomFinance.WinUI.Helpers;
using Microsoft.Windows.AppNotifications;
using Velopack;

namespace AtomFinance.WinUI;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build()
            .SetArgs(args)
            .OnBeforeUninstallFastCallback(_ =>
            {
                try
                {
                    AppNotificationManager.Default.UnregisterAll();
                }
                catch (Exception ex)
                {
                    ErrorLog.Log("Uninstall", ex);
                }
            })
            .Run();

        XamlGeneratedProgram.XamlGeneratedMain();
    }
}
