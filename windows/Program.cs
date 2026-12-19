namespace Vocee;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, @"Local\Vocee", out bool isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show("Vocee is already running. Look for the microphone in the tray.", "Vocee");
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
