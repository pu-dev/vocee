using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace Vocee;

/// <summary>
/// UI text. English lives in Strings.resx, Polish in Strings.pl.resx. Windows picks
/// the file from the display language (CurrentUICulture); anything else gets English.
/// Each property name is its key in the .resx files.
/// </summary>
static class Strings
{
    static readonly ResourceManager Resources = new("Vocee.Strings", typeof(Strings).Assembly);
    static readonly CultureInfo SystemUICulture = CultureInfo.CurrentUICulture;

    /// <summary>Switches the UI text. Text already on screen keeps its old language until redrawn.</summary>
    public static void Apply(AppLanguage language)
    {
        var culture = language switch
        {
            AppLanguage.English => CultureInfo.GetCultureInfo("en"),
            AppLanguage.Polish => CultureInfo.GetCultureInfo("pl"),
            _ => SystemUICulture,
        };
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    static string Get([CallerMemberName] string key = "") =>
        Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    static string Format(string format, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);

    // Program
    public static string AlreadyRunning => Get();

    // Tray
    public static string MenuStartRecording => Get();
    public static string MenuStopRecording => Get();
    public static string MenuOpenVocee => Get();
    public static string TrayRecording => Get();
    public static string TrayTranscribing => Get();
    public static string TrayIdle(string hotkey) => Format(Get(), hotkey);
    public static string CopiedClickAndPaste => Get();
    public static string CouldNotStartRecording(string reason) => Format(Get(), reason);
    public static string TranscriptionFailed(string reason) => Format(Get(), reason);
    public static string InvalidHotkey(string hotkey) => Format(Get(), hotkey);
    public static string HotkeyTaken(string hotkey) => Format(Get(), hotkey);

    // Main window: General tab
    public static string TabGeneral => Get();
    public static string ButtonOpenLog => Get();
    public static string ButtonQuit => Get();
    public static string ButtonUninstall => Get();
    public static string ConfirmUninstall => Get();

    // Main window: Settings tab
    public static string TabSettings => Get();
    public static string LabelServer => Get();
    public static string LabelModel => Get();
    public static string LabelSpeechLanguage => Get();
    public static string LabelHotkey => Get();
    public static string LabelAppLanguage => Get();
    public static string AppLanguageSystem => Get();
    public static string LabelWaveformSize => Get();
    public static string PasteOnFinish => Get();
    public static string StartWithWindows => Get();
    public static string ButtonTest => Get();
    public static string ButtonSave => Get();
    public static string ButtonCancel => Get();
    public static string HotkeyPrompt => Get();
    public static string Checking => Get();
    public static string ConnectedTo(string url) => Format(Get(), url);
    public static string NotReachable(string reason) => Format(Get(), reason);
    public static string EnterValidUrl => Get();
    public static string CouldNotSave(string reason) => Format(Get(), reason);

    // Server errors
    public static string SttRequestFailed(int status, string body) => Format(Get(), status, body);
    public static string SttMissingText => Get();
    public static string SttServerBusy => Get();

    // App languages: each in its own language, so they can be found in either UI.
    public static string AppLanguageName(AppLanguage language) => language switch
    {
        AppLanguage.English => "English",
        AppLanguage.Polish => "Polski",
        _ => AppLanguageSystem,
    };

    // Speech languages
    public static string LanguageName(WhisperLanguage language) => Get("Language" + language);
}

enum AppLanguage
{
    System,
    English,
    Polish,
}
