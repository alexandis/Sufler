<p align="center"><img src="Assets/Sufler.png" width="128" alt="Sufler"></p>

# Sufler

*"Sufler" is the Ukrainian word for a theatre prompter, the person who quietly feeds actors their next lines. This program does the same while you type.*

Sufler is a background Windows program that works in any application — text editors, browsers, messengers built with Qt, Electron or WebView2. While you type, it shows a small popup with word completions and spelling corrections in the language of the current keyboard layout, and, optionally, grammar fixes for the whole paragraph. Everything runs offline: dictionaries and LanguageTool are downloaded once.

## Installation

Download `Sufler-Setup-<version>.exe` from the repository's **Releases** page and run it. Or take `Sufler-Portable-<version>.zip` from the same page: it holds a single `Sufler.exe` that runs from any folder (see [Using the portable exe](#using-the-portable-exe)).

- No administrator rights are needed: Sufler is installed for the current user into `%LOCALAPPDATA%\Programs\Sufler`.
- Nothing else has to be installed first: the .NET runtime is included. Language data is downloaded on the first start (see below).
- Windows 10 version 1607 or later, or Windows 11, on an x64 PC.
- The installer is not code-signed, so SmartScreen may warn about an unknown publisher: choose **More info → Run anyway**.
- Installing a newer version over a running Sufler closes it first. Uninstalling (Settings → Apps) asks whether to delete the downloaded dictionaries, the grammar checker and the settings in `%LOCALAPPDATA%\Sufler`.

## Building

Requires Visual Studio 2026 or the .NET 10 SDK. Clone the repository (in Visual Studio: **Clone a repository**, then paste the repository URL) and pick one of these:

- **Portable exe** — a single self-contained `Sufler.exe` (about 70 MB) that runs from any folder, with no .NET installed. In Visual Studio: right-click the **Sufler** project → **Publish…** → profile **Portable** → **Publish**. Or from the command line: `dotnet publish Sufler.csproj -p:PublishProfile=Portable`. The result is `publish\portable\Sufler.exe`.
- **Installer** — run `powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1`. It needs only the .NET SDK: it downloads a pinned, hash-checked Inno Setup into `installer\.tools` and writes `installer\out\Sufler-Setup-<version>.exe`.
- **Development build** — open `Sufler.slnx`, choose **Release** and build. This build needs the .NET 10 Desktop Runtime, which comes with Visual Studio.

### Using the portable exe

- Put `Sufler.exe` in any folder you like and start it. Each start registers the exe's current location for autostart, so after moving it, start it once from the new place.
- To update: **Exit** from the tray menu, replace `Sufler.exe`, start it again.
- To remove: turn off **Start with Windows** in the settings, **Exit**, delete `Sufler.exe`. Downloaded dictionaries, the grammar checker and the settings stay in `%LOCALAPPDATA%\Sufler`; delete that folder too if you don't need them.

## Releasing

The **Installer** workflow (GitHub Actions) builds the installer and the portable exe on a Windows machine and tests them: install, start, upgrade over a running instance and uninstall; the portable exe is started from an arbitrary folder and asked to exit.

- Push a tag to publish a release: `git tag v1.2.0` and `git push origin v1.2.0`. The version is taken from the tag; `Sufler-Setup-<version>.exe` and `Sufler-Portable-<version>.zip` are attached to the new release.
- **Actions → Installer → Run workflow** builds test copies without a release; they are attached to the run as an artifact.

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
