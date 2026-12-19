namespace Vocee;

[Flags]
enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

readonly record struct Hotkey(HotkeyModifiers Modifiers, Keys Key)
{
    /// <summary>Parses strings like "Ctrl+Space", "Ctrl+Shift+D" or "F9".</summary>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var modifiers = HotkeyModifiers.None;
        Keys? key = null;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control": modifiers |= HotkeyModifiers.Control; break;
                case "alt": modifiers |= HotkeyModifiers.Alt; break;
                case "shift": modifiers |= HotkeyModifiers.Shift; break;
                case "win" or "windows": modifiers |= HotkeyModifiers.Win; break;
                default:
                    if (key != null || !TryParseKey(part, out var k)) return false;
                    key = k;
                    break;
            }
        }

        if (key is null) return false;
        hotkey = new Hotkey(modifiers, key.Value);
        return true;
    }

    static bool TryParseKey(string text, out Keys key)
    {
        key = Keys.None;
        if (text.Length == 1 && char.IsAsciiDigit(text[0]))
        {
            key = Keys.D0 + (text[0] - '0');
            return true;
        }
        if (int.TryParse(text, out _)) return false;
        return Enum.TryParse(text, ignoreCase: true, out key) && !IsModifierKey(key);
    }

    /// <summary>The combination pressed in a KeyDown event, or null while only modifiers are down.</summary>
    public static Hotkey? FromKeyEvent(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.None || IsModifierKey(e.KeyCode)) return null;
        var modifiers = HotkeyModifiers.None;
        if (e.Control) modifiers |= HotkeyModifiers.Control;
        if (e.Alt) modifiers |= HotkeyModifiers.Alt;
        if (e.Shift) modifiers |= HotkeyModifiers.Shift;
        return new Hotkey(modifiers, e.KeyCode);
    }

    static bool IsModifierKey(Keys key) =>
        (key & Keys.Modifiers) != 0 || key is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
            or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or Keys.Menu or Keys.LMenu or Keys.RMenu
            or Keys.LWin or Keys.RWin;

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(Key.ToString());
        return string.Join("+", parts);
    }
}

/// <summary>
/// Hidden message-only window that owns system-wide hotkeys registered with
/// RegisterHotKey. Windows posts WM_HOTKEY here no matter which app has focus,
/// and no special permission is needed (unlike macOS Accessibility).
/// </summary>
sealed class HotkeyWindow : NativeWindow, IDisposable
{
    readonly HashSet<int> registered = [];

    public event Action<int>? Pressed;

    public HotkeyWindow()
    {
        CreateHandle(new CreateParams { Parent = NativeMethods.HWND_MESSAGE });
    }

    /// <summary>Returns false if another app already owns the combination.</summary>
    public bool Register(int id, Hotkey hotkey)
    {
        Unregister(id);
        uint modifiers = (uint)hotkey.Modifiers | NativeMethods.MOD_NOREPEAT;
        if (!NativeMethods.RegisterHotKey(Handle, id, modifiers, (uint)(hotkey.Key & Keys.KeyCode)))
            return false;
        registered.Add(id);
        return true;
    }

    public void Unregister(int id)
    {
        if (registered.Remove(id))
            NativeMethods.UnregisterHotKey(Handle, id);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
            Pressed?.Invoke((int)m.WParam);
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        foreach (var id in registered.ToArray()) Unregister(id);
        DestroyHandle();
    }
}
