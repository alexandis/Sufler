<p align="center"><img src="Assets/Sufler.png" width="128" alt="Sufler"></p>

# Sufler

*"Sufler" is the Ukrainian word for a theatre prompter, the person who quietly feeds actors their next lines. This program does the same while you type.*

Sufler is a background Windows program that works in any application — text editors, browsers, messengers built with Qt, Electron or WebView2. While you type, it shows a small popup with word completions and spelling corrections in the language of the current keyboard layout, and, optionally, grammar fixes for the whole paragraph. Everything runs offline: dictionaries and LanguageTool are downloaded once.

## Requirements

- Windows 10 version 1607 or later, or Windows 11.
- Visual Studio 2026 (or the .NET 10 SDK) to build.
- The .NET 10 Desktop Runtime to run a framework-dependent build.

## Building

1. Open `Sufler.slnx` in Visual Studio 2026, choose **Release** and build.
2. Or build a single executable without the bundled runtime:

   ```
   dotnet publish Sufler.csproj -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o publish
   ```

3. Copy `Sufler.exe` to a permanent folder (for example `%LOCALAPPDATA%\Programs\Sufler`) and start it from there. Autostart registers the path of the executable that is running.

## First start

- Sufler detects the languages of the installed keyboard layouts and downloads their dictionaries (Hunspell dictionaries from the LibreOffice repository and FrequencyWords frequency lists), a few megabytes per language.
- The icon appears in the notification area. Double-click it to open the settings.
- Starting with Windows is enabled by default (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).

## How it works

- **While typing.** After a short pause, Sufler suggests completions and corrections for the word at the caret. Accents are handled: `nino` offers `niño`, `cancion` offers `canción`.
- **Editing an existing word.** Sufler reads the text around the caret from the field itself (UI Automation), so it always works with the whole word, even if you moved the caret with the mouse and retyped only part of it.
- **Clicking a word.** Click inside any word in an editable field and, after the pause, Sufler offers similar words and corrections for it, so a word can be changed again later.
- **Grammar** (optional, see below). After a word is finished, LanguageTool checks the whole paragraph around the caret. The popup offers **Fix all** and each finding separately, wherever it is in the paragraph; fixes before the caret do not move it. A finding you have seen does not pop up again while you keep typing, and **Esc** dismisses the shown findings for the rest of the session. Clicking a flagged word shows its fixes again.

If a field does not expose its text (some custom controls), Sufler falls back to the text you typed since the caret last moved; clicking words does not work there.

## Grammar checking (optional)

Turn it on with the tray menu item **Grammar checking** or in the settings. The first time, Sufler downloads:

- LanguageTool (about 250 MB, `languagetool.org/download/LanguageTool-stable.zip`);
- a portable Java 21 runtime (Eclipse Temurin JRE, about 45 MB).

The local LanguageTool server listens only on `127.0.0.1` and uses up to 1 GB of RAM (configurable).

## Keys

| Action | Key |
|---|---|
| Select next / previous suggestion | Tab / Shift+Tab |
| Move through the list (once something is selected) | ↑ / ↓ |
| Apply the selected suggestion | Enter |
| Close the list (and dismiss shown grammar findings) | Esc |
| Apply a suggestion with the mouse | click it |

The colored mark on the left: blue is a completion, orange a spelling correction, green a grammar fix.

When the popup is closed or nothing is selected, Tab and Enter work in the application as usual.

## Settings

Stored in `%LOCALAPPDATA%\Sufler\settings.json`; most of them are also in the settings window.

- `DelayMs` — pause after the last key or click before suggestions appear.
- `InsertMethod` — `Unicode` (simulated typing) or `Clipboard` (Ctrl+V). Long grammar fixes always go through the clipboard.
- `ClipboardProcesses` — programs that always get text through the clipboard.
- `ExcludedProcesses` — programs where Sufler stays silent.
- `UseUiAutomation` — read the text and caret position through UI Automation (needed for clicking words and for editing in the middle of text). In Chromium-based apps this turns on their accessibility support, which costs them a little performance.
- `LayoutLanguageOverrides` — for a layout whose language differs from the language you write in. Key: the layout id (8 hex digits, written to `sufler.log` whenever the layout changes) or the LANGID (4 hex digits). Example for "US International" used to write Spanish:

  ```json
  "LayoutLanguageOverrides": { "F0010409": "es" }
  ```

Dictionaries are available for Ukrainian, English, Spanish, Russian, German, Polish, Italian and Portuguese.

## Data

`%LOCALAPPDATA%\Sufler`:

- `dictionaries\<language>\` — dictionaries;
- `languagetool\`, `jre\` — LanguageTool and Java;
- `settings.json`, `sufler.log` (typed text is never written to the log).

## Known limitations

- Programs running as administrator are out of reach unless Sufler also runs as administrator (Windows UIPI).
- Password fields are skipped when the application reports them (classic Win32 controls and UI Automation). Password managers are excluded by default; add other sensitive programs to `ExcludedProcesses`.
- Text inserted by pasting, by the application's own autocorrect or through an IME is only seen when the field exposes its text.
- If the caret position cannot be determined, the popup appears next to the mouse pointer.

## Icon

`Assets/Sufler.ico` contains 16, 20, 24, 32, 40, 48, 64 and 256 px frames; the 16–24 px frames are simplified for the notification area. The icon is generated by `tools/icon` (Python, `pip install cairocffi pillow`):

```
python tools/icon/make_ico.py Assets/Sufler.ico Assets/Sufler.png
```

## Third-party components

- [WeCantSpell.Hunspell](https://github.com/aarondandy/WeCantSpell.Hunspell), a .NET port of Hunspell (MPL/LGPL/GPL).
- [LibreOffice dictionaries](https://github.com/LibreOffice/dictionaries), [FrequencyWords](https://github.com/hermitdave/FrequencyWords), [LanguageTool](https://languagetool.org), [Eclipse Temurin](https://adoptium.net). See their repositories for licenses.
