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
    readonly Icon idleIcon = TrayIcons.Microphone(recording: false);
    readonly Icon recordingIcon = TrayIcons.Microphone(recording: true);

    bool isRecording;
    bool isStopping;
    int pendingTranscriptions;
    SettingsForm? settingsForm;

    public TrayContext()
    {
        overlay = new WaveformForm(settings);
        recorder.Level += overlay.Push;

        recordItem = new ToolStripMenuItem("Start recording", null, (_, _) => Toggle());
        var menu = new ContextMenuStrip();
        menu.Items.Add(recordItem);
        menu.Items.Add("Settings…", null, (_, _) => OpenSettings());
        menu.Items.Add("Open log", null, (_, _) => OpenLog());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit Vocee", null, (_, _) => Quit());
        menu.Opening += (_, _) => recordItem.Text = isRecording ? "Stop recording" : "Start recording";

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
            ShowError($"Could not start recording: {ex.Message}");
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
                tray.ShowBalloonTip(3000, "Vocee", "Copied to clipboard. Click where you want it and press Ctrl+V.", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            Log.Write($"transcribe FAILED: {ex}");
            ShowError($"Transcription failed: {ex.Message}");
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
            ShowError($"Invalid hotkey \"{settings.Hotkey}\". Pick one in Settings.");
            return false;
        }
        if (hotkeys.Register(HotkeyIdToggle, hotkey))
        {
            Log.Write($"registered hotkey {hotkey}");
            return true;
        }
        Log.Write($"failed to register hotkey {hotkey}");
        ShowError($"{hotkey} is already used by another app (or by a Windows input language switch). Pick a different hotkey in Settings.");
        return false;
    }

    void UpdateTrayState()
    {
        tray.Icon = isRecording ? recordingIcon : idleIcon;
        tray.Text = isRecording ? "Vocee: recording (press the hotkey or Esc to stop)"
            : pendingTranscriptions > 0 ? "Vocee: transcribing…"
            : $"Vocee: press {settings.Hotkey} to dictate";
    }

    void OpenSettings()
    {
        if (settingsForm is { IsDisposed: false })
        {
            settingsForm.Activate();
            return;
        }

        // Release the hotkey so it can be captured by the settings field.
        hotkeys.Unregister(HotkeyIdToggle);
        settingsForm = new SettingsForm(settings);
        settingsForm.FormClosed += (_, _) =>
        {
            settingsForm = null;
            RegisterToggleHotkey();
            UpdateTrayState();
        };
        settingsForm.Show();
        settingsForm.Activate();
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

    void Quit()
    {
        Log.Write("quit");
        recorder.Abort();
        hotkeys.Dispose();
        tray.Visible = false;
        tray.Dispose();
        overlay.Dispose();
        ExitThread();
    }
}
