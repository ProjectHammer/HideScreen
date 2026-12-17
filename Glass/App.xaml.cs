using System.Windows;

namespace Glass;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var overlay = new OverlayWindow();
        overlay.Show();

        var controls = new MainWindow(overlay);
        MainWindow = controls;
        controls.RestoreSettings();
        controls.Show();
    }
}
