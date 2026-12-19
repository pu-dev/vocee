using System.Runtime.InteropServices;
using System.Text;

namespace Vocee;

enum PasteResult
{
    Pasted,
    CopiedOnly,
    /// <summary>The taskbar or tray had focus (e.g. recording was started by clicking the tray icon).</summary>
    TaskbarFocused,
    Empty,
}

static class Paster
{
    /// <summary>Copies text to the clipboard and, if asked, sends Ctrl+V to the active window.</summary>
    public static async Task<PasteResult> CopyAndPasteAsync(string text, bool paste)
    {
        if (string.IsNullOrEmpty(text)) return PasteResult.Empty;

        // Retries cover the clipboard being briefly locked by another app.
        Clipboard.SetDataObject(text, true, 10, 50);
        if (!paste) return PasteResult.CopiedOnly;

        // If Shift/Alt/Win are still held, Ctrl+V would turn into a different shortcut.
        await WaitForModifiersReleasedAsync(TimeSpan.FromSeconds(1));

        if (IsShellWindow(NativeMethods.GetForegroundWindow())) return PasteResult.TaskbarFocused;

        await Task.Delay(30);
        SendCtrlV();
        return PasteResult.Pasted;
    }

    static async Task WaitForModifiersReleasedAsync(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline && AnyModifierDown())
            await Task.Delay(20);
    }

    static bool AnyModifierDown()
    {
        int[] keys = [NativeMethods.VK_SHIFT, NativeMethods.VK_CONTROL, NativeMethods.VK_MENU, NativeMethods.VK_LWIN, NativeMethods.VK_RWIN];
        return keys.Any(k => (NativeMethods.GetAsyncKeyState(k) & 0x8000) != 0);
    }

    static bool IsShellWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        var name = new StringBuilder(256);
        NativeMethods.GetClassName(hwnd, name, name.Capacity);
        return name.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"
            or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland";
    }

    /// <summary>
    /// Note: Windows silently drops this if the active window runs as
    /// administrator and Vocee does not.
    /// </summary>
    static void SendCtrlV()
    {
        NativeMethods.INPUT[] inputs =
        [
            Key(NativeMethods.VK_CONTROL, up: false),
            Key(NativeMethods.VK_V, up: false),
            Key(NativeMethods.VK_V, up: true),
            Key(NativeMethods.VK_CONTROL, up: true),
        ];
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
        if (sent != inputs.Length)
            Log.Write($"SendInput sent {sent}/{inputs.Length} events, error {Marshal.GetLastWin32Error()}");
    }

    static NativeMethods.INPUT Key(ushort vk, bool up) => new()
    {
        type = NativeMethods.INPUT_KEYBOARD,
        U = new NativeMethods.InputUnion
        {
            ki = new NativeMethods.KEYBDINPUT { wVk = vk, dwFlags = up ? NativeMethods.KEYEVENTF_KEYUP : 0 },
        },
    };
}
