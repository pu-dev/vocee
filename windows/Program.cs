using Velopack;

namespace Vocee;

static class Program
{
    [STAThread]
    static void Main()
    {
        // Must run first: when the installer, updater or uninstaller starts Vocee with a
        // hook argument, this handles it and exits. In a normal launch it returns at once.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => StartWithWindows.SetEnabled(false))
            .Run();

        using var mutex = new Mutex(initiallyOwned: true, @"Local\Vocee", out bool isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show(Strings.AlreadyRunning, "Vocee");
            return;
        }

        ApplicationConfiguration.Initialize();
        // Make sure `await` continuations come back to the UI thread even
        // though the app has no Form when the message loop starts.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

        Application.ThreadException += (_, e) => Log.Write($"unhandled UI exception: {e.Exception}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"unhandled exception: {e.ExceptionObject}");

        Application.Run(new TrayContext());
    }
}
