using System;
using System.Windows;

namespace Svaram.Setup;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool silent = false;
        string installDir = InstallerEngine.DefaultInstallDir;
        bool startMenu = true;
        bool desktop = false;
        bool regUninstall = true;
        bool launch = true;
        string? sourceZip = null;

        for (int i = 0; i < e.Args.Length; i++)
        {
            string arg = e.Args[i];
            if (arg.Equals("--silent", StringComparison.OrdinalIgnoreCase) || arg.Equals("/S", StringComparison.OrdinalIgnoreCase))
            {
                silent = true;
            }
            else if (arg.Equals("--no-launch", StringComparison.OrdinalIgnoreCase))
            {
                launch = false;
            }
            else if (arg.Equals("--no-registry", StringComparison.OrdinalIgnoreCase))
            {
                regUninstall = false;
            }
            else if (arg.Equals("--no-start-menu", StringComparison.OrdinalIgnoreCase))
            {
                startMenu = false;
            }
            else if (arg.Equals("--desktop-shortcut", StringComparison.OrdinalIgnoreCase))
            {
                desktop = true;
            }
            else if (arg.Equals("--install-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < e.Args.Length)
            {
                installDir = e.Args[++i];
            }
            else if (arg.Equals("--source-zip", StringComparison.OrdinalIgnoreCase) && i + 1 < e.Args.Length)
            {
                sourceZip = e.Args[++i];
            }
        }

        var options = new InstallOptions(installDir, startMenu, desktop, regUninstall, launch, sourceZip);
        if (silent)
        {
            try
            {
                InstallerEngine.Install(options);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Setup failed: {ex.Message}");
                Shutdown(1);
            }
            return;
        }

        var window = new SetupWindow(options);
        MainWindow = window;
        window.Show();
    }
}
