using Velopack;

namespace AtomFinance.WinUI;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack handles install, update and uninstall hooks here, before WinUI starts.
        VelopackApp.Build()
            .SetArgs(args)
            .Run();

        XamlGeneratedProgram.XamlGeneratedMain();
    }
}
