using System.Diagnostics;

namespace Vocee;

/// <summary>
/// The app itself: a tray icon with no main window. Ctrl+Space (configurable)
/// toggles recording; Escape also stops while recording. When recording stops,
/// the audio is sent to the whisper server, the text is put on the clipboard
/// and Ctrl+V is sent to the active window.
/// </summary>
sealed class TrayContext : ApplicationContext
{
    const int HotkeyIdToggle = 1;
    const int HotkeyIdEscape = 2;

    readonly AppSettings settings = AppSettings.Load();
    readonly HotkeyWindow hotkeys = new();
    readonly AudioRecorder recorder = new();
    readonly WaveformForm overlay;
    readonly NotifyIcon tray;
    readonly ToolStripMenuItem recordItem;
    readonly ToolStripMenuItem openItem;
    readonly Icon idleIcon = TrayIcons.Microphone(recording: false);
    readonly Icon recordingIcon = TrayIcons.Microphone(recording: true);

    bool isRecording;
    bool isStopping;
    int pendingTranscriptions;
    MainForm? mainForm;

    public TrayContext()
    {
        Strings.Apply(settings.AppLanguage);
        overlay = new WaveformForm(settings);
        recorder.Level += overlay.Push;

        recordItem = new ToolStripMenuItem("", null, (_, _) => Toggle());
        openItem = new ToolStripMenuItem("", null, (_, _) => OpenMainWindow());
        var menu = new ContextMenuStrip();
        menu.Items.AddRange([recordItem, openItem]);
        // Set the texts on every open, so a language change in Settings shows up here too.
        menu.Opening += (_, _) => UpdateMenuTexts();

        tray = new NotifyIcon { Icon = idleIcon, ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) Toggle();
        };

        hotkeys.Pressed += OnHotkey;
        RegisterToggleHotkey();
        UpdateTrayState();
        Log.Write("started");
    }

    void OnHotkey(int id)
    {
        Log.Write($"hotkey id={id} isRecording={isRecording}");
        if (id == HotkeyIdEscape)
        {
            if (isRecording && !isStopping) _ = StopAndTranscribeAsync();
            return;
        }
        Toggle();
    }

    void Toggle()
    {
        if (isStopping) return;
        if (isRecording) _ = StopAndTranscribeAsync();
        else StartRecording();
    }

    void StartRecording()
    {
        try
        {
            recorder.Start();
        }
        catch (Exception ex)
        {
            Log.Write($"could not start recording: {ex}");
            ShowError(Strings.CouldNotStartRecording(ex.Message));
            return;
        }

        isRecording = true;
        // Escape is only grabbed while recording, so other apps keep it otherwise.
        if (!hotkeys.Register(HotkeyIdEscape, new Hotkey(HotkeyModifiers.None, Keys.Escape)))
            Log.Write("failed to register escape hotkey");
        overlay.ShowOverlay();
        UpdateTrayState();
    }

    async Task StopAndTranscribeAsync()
    {
        isStopping = true;
        isRecording = false;
        hotkeys.Unregister(HotkeyIdEscape);
        overlay.Hide();
        pendingTranscriptions++;
        UpdateTrayState();

        try
        {
            byte[] pcm;
            try { pcm = await recorder.StopAsync(); }
            finally { isStopping = false; }

            var wav = AudioRecorder.EncodeWav(pcm);
            Log.Write($"stopAndTranscribe pcm={pcm.Length} bytes wav={wav.Length} bytes");

            var client = SttClient.FromEnvironment(settings.SttBaseUrl, settings.WhisperModel, settings.WhisperLanguage);
            var text = await client.TranscribeAsync(wav);
            Log.Write($"transcribe succeeded, text length={text.Length} pasteOnFinish={settings.PasteOnFinish}");

            var result = await Paster.CopyAndPasteAsync(text, settings.PasteOnFinish);
            Log.Write($"paste result: {result}");
            if (result == PasteResult.TaskbarFocused)
                tray.ShowBalloonTip(3000, "Vocee", Strings.CopiedClickAndPaste, ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            Log.Write($"transcribe FAILED: {ex}");
            ShowError(Strings.TranscriptionFailed(ex.Message));
        }
        finally
        {
            pendingTranscriptions--;
            UpdateTrayState();
        }
    }

    bool RegisterToggleHotkey()
    {
        if (!Hotkey.TryParse(settings.Hotkey, out var hotkey))
        {
            ShowError(Strings.InvalidHotkey(settings.Hotkey));
            return false;
        }
        if (hotkeys.Register(HotkeyIdToggle, hotkey))
        {
            Log.Write($"registered hotkey {hotkey}");
            return true;
        }
        Log.Write($"failed to register hotkey {hotkey}");
        ShowError(Strings.HotkeyTaken(hotkey.ToString()));
        return false;
    }

    void UpdateMenuTexts()
    {
        recordItem.Text = isRecording ? Strings.MenuStopRecording : Strings.MenuStartRecording;
        openItem.Text = Strings.MenuOpenVocee;
    }

    void UpdateTrayState()
    {
        tray.Icon = isRecording ? recordingIcon : idleIcon;
        tray.Text = isRecording ? Strings.TrayRecording
            : pendingTranscriptions > 0 ? Strings.TrayTranscribing
            : Strings.TrayIdle(settings.Hotkey);
    }

    void OpenMainWindow()
    {
        if (mainForm is { IsDisposed: false })
        {
            mainForm.Activate();
            return;
        }

        // Release the hotkey so it can be captured by the settings field.
        hotkeys.Unregister(HotkeyIdToggle);
        // Only an installed copy can uninstall itself; a portable or dev copy has no Update.exe.
        Action? uninstall = Installer.UpdateExePath is not null ? Uninstall : null;
        mainForm = new MainForm(settings, OpenLog, Quit, uninstall);
        mainForm.FormClosed += (_, _) =>
        {
            mainForm = null;
            RegisterToggleHotkey();
            UpdateTrayState();
        };
        mainForm.Show();
        mainForm.Activate();
    }

    static void OpenLog()
    {
        if (!File.Exists(Log.FilePath)) Log.Write("log opened");
        Process.Start(new ProcessStartInfo(Log.FilePath) { UseShellExecute = true });
    }

    void ShowError(string message)
    {
        if (message.Length > 250) message = message[..250] + "…";
        tray.ShowBalloonTip(5000, "Vocee", message, ToolTipIcon.Warning);
    }

    void Uninstall()
    {
        var answer = MessageBox.Show(Strings.ConfirmUninstall, "Vocee", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;
        Log.Write("uninstall requested");
        // The same command Settings → Apps runs. Update.exe stops anything still running from the
        // install folder (this process too, if Quit is slow), removes the app and reports when done.
        Process.Start(new ProcessStartInfo(Installer.UpdateExePath!, "--uninstall") { UseShellExecute = false });
        Quit();
    }

    void Quit()
    {
        Log.Write("quit");
        mainForm?.Close();
        recorder.Abort();
        hotkeys.Dispose();
        tray.Visible = false;
        tray.Dispose();
        overlay.Dispose();
        ExitThread();
    }
}
