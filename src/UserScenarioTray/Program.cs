using System.Threading;

namespace UserScenarioTray;

internal static class Program
{
    // Held for the lifetime of the process to enforce a single running instance.
    private static Mutex? _singleInstanceMutex;

    [STAThread]
    private static void Main()
    {
        // Use a fixed, unlikely-to-collide name so a second launch exits immediately.
        const string mutexName = @"Global\UserScenarioTray_9E1C4B7A_SingleInstance";
        _singleInstanceMutex = new Mutex(initiallyOwned: true, mutexName, out bool createdNew);
        if (!createdNew)
        {
            // Another instance already owns the tray icon.
            return;
        }

        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new TrayApplicationContext());
        }
        finally
        {
            _singleInstanceMutex.ReleaseMutex();
            _singleInstanceMutex.Dispose();
        }
    }
}
