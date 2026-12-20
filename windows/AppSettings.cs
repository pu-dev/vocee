using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Vocee;

/// <summary>Stored as JSON in %APPDATA%\Vocee\settings.json.</summary>
sealed class AppSettings
{
    public const string DefaultSttBaseUrl = "http://127.0.0.1:9991";

    /// <summary>Address of the whisper server (the one running on the Mac).</summary>
    public string SttBaseUrl { get; set; } = DefaultSttBaseUrl;

    public WhisperModel WhisperModel { get; set; } = WhisperModel.Turbo;

    /// <summary>Language of the speech, passed to whisper.</summary>
    public WhisperLanguage WhisperLanguage { get; set; } = WhisperLanguage.Auto;

    /// <summary>After transcribing, send Ctrl+V to the active window.</summary>
    public bool PasteOnFinish { get; set; } = true;

    /// <summary>Multiplier for the waveform bar height. 1.0 is the default look.</summary>
    public double BarScale { get; set; } = 1.0;

    public string Hotkey { get; set; } = "Ctrl+Space";

    /// <summary>Language of the app's own text. System follows the Windows display language.</summary>
    public AppLanguage AppLanguage { get; set; } = AppLanguage.System;

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vocee", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions) ?? new();
        }
        catch (Exception ex)
        {
            Log.Write($"failed to load settings, using defaults: {ex.Message}");
        }
        return new();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
    }
}

/// <summary>"Start when I sign in" via the per-user Run registry key.</summary>
static class StartWithWindows
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "Vocee";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}

static class Theme
{
    const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Taskbar/tray theme.</summary>
    public static bool SystemUsesLightTheme => Read("SystemUsesLightTheme");

    public static bool AppsUseLightTheme => Read("AppsUseLightTheme");

    static bool Read(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue(name) is not int value || value != 0;
    }
}

static class Log
{
    static readonly object Gate = new();

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vocee", "vocee-debug.log");

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never take the app down.
        }
    }
}

/// <summary>Where Velopack's Setup put the app, if it did.</summary>
static class Installer
{
    /// <summary>
    /// Setup installs to %LOCALAPPDATA%\Vocee\current\Vocee.exe with Update.exe one folder up.
    /// Null for a portable or dev copy.
    /// </summary>
    public static string? UpdateExePath { get; } = Find();

    static string? Find()
    {
        var appDir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
        if (!appDir.Name.Equals("current", StringComparison.OrdinalIgnoreCase) || appDir.Parent is null) return null;
        var updateExe = Path.Combine(appDir.Parent.FullName, "Update.exe");
        return File.Exists(updateExe) ? updateExe : null;
    }
}
