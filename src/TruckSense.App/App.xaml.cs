using System.Windows;
namespace TruckSense.App;
public partial class App : Application
{
    Mutex? instance;
    protected override void OnStartup(StartupEventArgs e)
    {
        instance = new Mutex(true, @"Local\TruckSense.App", out var first);
        if (!first) { MessageBox.Show("TruckSense läuft bereits. Bitte das vorhandene Fenster verwenden.", "TruckSense"); Shutdown(); return; }
        base.OnStartup(e);
    }
    protected override void OnExit(ExitEventArgs e) { instance?.Dispose(); base.OnExit(e); }
}
