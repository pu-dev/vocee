# Vocee for Windows

Tray app. Press **Ctrl+Space** anywhere to start recording, then press Ctrl+Space or Esc to stop. The audio goes to the whisper server running on the Mac (`mlx-whisper`). The text is copied to the clipboard and pasted into the active window.

Left-click the tray microphone to start or stop recording. Right-click it for **Start recording** and **Open Vocee**. The Vocee window has two tabs: **General** (Open log, Quit, and Uninstall on installed copies) and **Settings**.

The app is in English and Polish. It follows the Windows display language, or you can pick a language under **App language** on the General tab of the Vocee window, which takes effect right away.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build. Nothing needs to be installed to run the built exe.

```bash
dev/build              # dist/win-x64/Vocee.exe
dev/build win-arm64    # Windows on ARM, e.g. Parallels on an Apple Silicon Mac
```

The build also works on the Mac, which can cross-compile it: `brew install --cask dotnet-sdk`, then run `dev/build`.

To run from source on Windows: `dotnet run`.

## Installer

The installer is built with [Velopack](https://velopack.io), which `dotnet tool restore` installs from [dotnet-tools.json](dotnet-tools.json). Like `dev/build`, it also runs on the Mac.

```bash
dev/package              # dist/releases/win-x64/Vocee-win-x64-Setup.exe
dev/package win-arm64    # dist/releases/win-arm64/Vocee-win-arm64-Setup.exe
```

- Setup installs for the current user only, with no admin prompt. It goes to `%LOCALAPPDATA%\Vocee`, adds Vocee to the Start menu and to Settings → Apps, then starts it.
- To uninstall, use **Uninstall Vocee…** on the General tab of the Vocee window, or Settings → Apps. Either way, it removes the app and turns off "Start with Windows". Settings in `%APPDATA%\Vocee` are kept.
- Each run also writes `Vocee-<rid>-Portable.zip`, a version that runs without installing.
- The version comes from `<Version>` in [Vocee.csproj](Vocee.csproj). Bump it for each release. Keep the old files in `dist/releases/<rid>`, so vpk can build a small delta update from the previous release.
- Nothing is code-signed yet, so Windows SmartScreen warns when Setup runs.
- To change the app icon, edit [dev/make-icon.swift](dev/make-icon.swift) and run `swift dev/make-icon.swift Vocee.ico` on a Mac.

## Reaching the whisper server on the Mac

`mlx-whisper/dev/run-local` starts uvicorn on `127.0.0.1`, so only the Mac itself can reach it. Pick one of:

- Change it to listen on the network: `uvicorn src.server:app --host 0.0.0.0 --port 9991`. Then set the server in Vocee Settings to `http://<mac-ip>:9991`. In Parallels, the Mac is usually `10.211.55.2`.
- Keep it local and tunnel from Windows: `ssh -N -L 9991:127.0.0.1:9991 you@mac`. The default `http://127.0.0.1:9991` then works unchanged.

The server has no authentication, so only expose it on a network you trust. Use the **Test** button in Settings to check the connection.

## Files

- Settings: `%APPDATA%\Vocee\settings.json`
- Log: `%LOCALAPPDATA%\Vocee\vocee-debug.log` (removed on uninstall)
- Start at sign-in: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Vocee` (a checkbox in Settings)

The `STT_BASE_URL`, `STT_MODEL` and `STT_API_KEY` environment variables override the settings, the same as on the Mac.

## Known limits

- **Hotkey already taken.** Ctrl+Space is the input-language or IME toggle on some systems. If Vocee can't register it, it shows a notification. Pick another hotkey in Settings.
- **Admin windows.** Windows blocks pasting into apps running as administrator unless Vocee also runs as administrator. The text is still on the clipboard.
- **Microphone access.** Settings → Privacy & security → Microphone → *Let desktop apps access your microphone* must be on. If it's off, recordings are silent.
- **Tray click.** If you start and stop recording by clicking the tray icon, the taskbar has focus, so Vocee only copies the text and tells you so. Use the hotkey to paste directly.
