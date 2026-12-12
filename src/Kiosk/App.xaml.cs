using System.IO;
using System.Windows;

namespace Kiosk;

public partial class App : Application
{
    Mutex? _single;

    public static string SettingsPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KioskSztukaObiektywu", "settings.json");

    public static string BrowserDataPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KioskSztukaObiektywu", "WebView2");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Elevated helper: applies the Windows locks and undoes them when the kiosk ends.
        if (e.Args is ["--guard", var sid, var alive, var lockName, var unlock, var done, var ready])
        {
            Shutdown(Guard.Run(sid, alive, lockName, unlock, done, ready));
            return;
        }

        DispatcherUnhandledException += (_, _) => Native.SetTaskbarVisible(true);

#if DEBUG
        if (e.Args is ["--preview", var home, var folder]) { Preview.Run(home, folder); return; }
#endif

        _single = new Mutex(true, @"Local\KioskSztukaObiektywu-single", out var first);
        if (!first) { Shutdown(); return; }

        Native.SetTaskbarVisible(true); // in case an earlier run was killed
        var settings = new SettingsWindow();
        settings.Closed += (_, _) =>
        {
            GuardClient.Close();
            Shutdown();
        };
        settings.Show();
        settings.PrepareLocks();
    }
}
