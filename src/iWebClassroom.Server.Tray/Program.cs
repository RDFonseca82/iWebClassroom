using System.Threading;

namespace IWebClassroom.Server.Tray;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var cloudMode = args.Contains("--cloud", StringComparer.OrdinalIgnoreCase) ||
                        AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)
                            .EndsWith("CloudServer", StringComparison.OrdinalIgnoreCase);
        if (!cloudMode && args.Contains("--open-admin", StringComparer.OrdinalIgnoreCase))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://localhost:7443/admin.html")
            {
                UseShellExecute = true
            });
            return;
        }

        using var mutex = new Mutex(true, cloudMode ? "Local\\iWebClassroom.CloudServer.Tray" : "Local\\iWebClassroom.Server.Tray", out var isFirstInstance);
        if (!isFirstInstance)
        {
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext(cloudMode));
    }
}
