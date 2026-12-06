using System;
using System.Threading.Tasks;
using System.Windows;

namespace Svaram.Setup;

public partial class SetupWindow : Window
{
    private readonly InstallOptions _initial;

    public SetupWindow(InstallOptions initial)
    {
        InitializeComponent();
        _initial = initial;
        InstallDirBox.Text = initial.InstallDir;
        StartMenuCheck.IsChecked = initial.CreateStartMenuShortcut;
        DesktopCheck.IsChecked = initial.CreateDesktopShortcut;
        LaunchCheck.IsChecked = initial.LaunchAfterInstall;
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e) =>
        Application.Current.Shutdown(0);

    private async void OnInstallClicked(object sender, RoutedEventArgs e)
    {
        InstallButton.IsEnabled = false;
        CancelButton.IsEnabled = false;

        var opts = new InstallOptions(
            InstallDirBox.Text.Trim(),
            StartMenuCheck.IsChecked == true,
            DesktopCheck.IsChecked == true,
            _initial.RegisterUninstall,
            LaunchCheck.IsChecked == true,
            _initial.ExternalPayloadZip);

        var progress = new Progress<string>(msg => StatusLabel.Text = msg);
        try
        {
            await Task.Run(() => InstallerEngine.Install(opts, progress));
            Application.Current.Shutdown(0);
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Installation failed: {ex.Message}";
            InstallButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
        }
    }
}
