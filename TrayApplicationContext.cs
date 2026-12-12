using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Sufler.Core;
using Sufler.Downloads;
using Sufler.Grammar;
using Sufler.Input;
using Sufler.Services;
using Sufler.UI;

namespace Sufler;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly DictionaryManager _dictionaries;
    private readonly Downloader _downloader = new();
    private readonly GrammarService _grammar = new();
    private readonly SuggestionPopup _popup = new();
    private readonly TypingController _controller;
    private readonly NotifyIcon _tray;
    private readonly Icon _icon;
    private readonly ToolStripMenuItem _enabledItem;
    private readonly ToolStripMenuItem _grammarItem;
    private readonly EventWaitHandle _exitRequest = new(false, EventResetMode.AutoReset, Program.ExitEventName);
    private readonly RegisteredWaitHandle _exitRequestWait;
    private AppSettings _settings;
    private SettingsForm? _settingsForm;
    private bool _downloading;
    private bool _exiting;

    public TrayApplicationContext(AppSettings settings, bool firstRun)
    {
        _settings = settings;
        _dictionaries = new DictionaryManager(new DictionaryStore(AppPaths.DictionariesDir));
        // The popup handle doubles as the UI-thread dispatcher, so it must exist before the first hook event.
        _ = _popup.Handle;
        // Lets the installer close the running instance cleanly before it replaces the files.
        _exitRequestWait = ThreadPool.RegisterWaitForSingleObject
        (
            _exitRequest,
            OnExitSignaled,
            null,
            Timeout.Infinite,
            executeOnlyOnce: true
        );
        _controller = new TypingController(settings, _dictionaries, _grammar, _popup);
        _controller.LanguageChanged += OnLanguageChanged;
        _grammar.StateChanged += UpdateTrayText;
        _enabledItem = new ToolStripMenuItem("Enabled", null, OnToggleEnabled) { Checked = settings.Enabled };
        _grammarItem = new ToolStripMenuItem("Grammar checking (LanguageTool)", null, OnToggleGrammar)
        {
            Checked = settings.GrammarEnabled
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add(_enabledItem);
        menu.Items.Add(_grammarItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Settings…", null, OnOpenSettings);
        menu.Items.Add("Update dictionaries", null, OnUpdateDictionaries);
        menu.Items.Add("Open data folder", null, OnOpenDataFolder);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, OnExit);
        _icon = AppIcons.Load(SystemInformation.SmallIconSize);
        _tray = new NotifyIcon { Icon = _icon, Text = "Sufler", ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += OnOpenSettings;
        try
        {
            _controller.Start();
        }
        catch (Win32Exception ex)
        {
            Log.Error("Hook installation failed", ex);
            ShowMessage($"Could not install the keyboard hook: {ex.Message}", MessageBoxIcon.Error);
        }
        Autostart.Apply(settings.StartWithWindows);
        UpdateTrayText();
        _popup.BeginInvoke(new Action(() => _ = InitializeAsync(firstRun)));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _exitRequestWait.Unregister(null);
            _exitRequest.Dispose();
            _controller.Dispose();
            _grammar.Dispose();
            _tray.Dispose();
            _icon.Dispose();
            _popup.Dispose();
            _downloader.Dispose();
        }
        base.Dispose(disposing);
    }

    private async Task InitializeAsync(bool firstRun)
    {
        try
        {
            if (firstRun)
            {
                ShowBalloon("Sufler is running", "Suggestions appear while you type. The menu is in the tray icon.");
            }
            await EnsureDictionariesAsync(_settings.Languages, onlyMissing: true);
            _dictionaries.Preload(_settings.Languages);
            if (_settings.GrammarEnabled)
            {
                await EnableGrammarAsync(askBeforeDownload: true);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Initialization failed", ex);
        }
    }

    private async Task<bool> EnsureDictionariesAsync(IEnumerable<string> languages, bool onlyMissing)
    {
        var store = _dictionaries.Store;
        var targets = languages
            .Select(LanguageCatalog.Find)
            .OfType<LanguageInfo>()
            .Where(language => !onlyMissing || !store.IsInstalled(language.Code))
            .ToList();
        if (targets.Count == 0 || _downloading)
        {
            return targets.Count == 0;
        }
        _downloading = true;
        var form = new DownloadProgressForm();
        form.Show();
        try
        {
            var progress = form.CreateProgress();
            foreach (var language in targets)
            {
                await DictionaryInstaller.InstallAsync(_downloader, store, language, progress, form.Token);
                _dictionaries.Invalidate(language.Code);
            }
            _dictionaries.Preload(targets.Select(language => language.Code));
            Log.Info($"Dictionaries installed: {string.Join(", ", targets.Select(language => language.Code))}");
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            Log.Error("Dictionary download failed", ex);
            ShowMessage($"Could not download dictionaries: {ex.Message}", MessageBoxIcon.Warning);
            return false;
        }
        finally
        {
            _downloading = false;
            form.Close();
            form.Dispose();
        }
    }

    private async Task EnableGrammarAsync(bool askBeforeDownload)
    {
        if (!LanguageToolInstaller.IsInstalled)
        {
            if (askBeforeDownload && !ConfirmLanguageToolDownload())
            {
                SetGrammarEnabled(false);
                return;
            }
            if (!await InstallLanguageToolAsync())
            {
                SetGrammarEnabled(false);
                return;
            }
        }
        var languages = _settings.Languages
            .Select(code => LanguageCatalog.Find(code)?.LanguageToolCode ?? code)
            .ToList();
        await _grammar.StartAsync(_settings.LanguageToolMemoryMb, languages);
        if (_grammar.LastError != null)
        {
            ShowBalloon("LanguageTool did not start", _grammar.LastError);
        }
    }

    private static bool ConfirmLanguageToolDownload()
    {
        const string message = "Grammar checking needs a one-time download of LanguageTool and Java (about 300 MB). "
            + "After that it works completely offline.\n\n"
            + "The local LanguageTool server uses up to 1 GB of RAM (configurable).\n\n"
            + "Download now?";
        return MessageBox.Show(message, "Sufler", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    }

    private async Task<bool> InstallLanguageToolAsync()
    {
        if (_downloading)
        {
            return false;
        }
        _downloading = true;
        var form = new DownloadProgressForm();
        form.Show();
        try
        {
            await LanguageToolInstaller.InstallAsync(_downloader, form.CreateProgress(), form.Token);
            return LanguageToolInstaller.IsInstalled;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Log.Error("LanguageTool installation failed", ex);
            ShowMessage($"Could not install LanguageTool: {ex.Message}", MessageBoxIcon.Warning);
            return false;
        }
        finally
        {
            _downloading = false;
            form.Close();
            form.Dispose();
        }
    }

    private void SetGrammarEnabled(bool enabled)
    {
        _settings.GrammarEnabled = enabled;
        _grammarItem.Checked = enabled;
        SaveSettings();
        UpdateTrayText();
    }

    private void OnLanguageChanged(string? language, IntPtr layout)
    {
        Log.Info($"Keyboard layout {KeyboardLayouts.LayoutId(layout)} -> {language ?? "unknown"}");
        UpdateTrayText();
    }

    private void OnToggleEnabled(object? sender, EventArgs e)
    {
        var updated = _settings.Clone();
        updated.Enabled = !_settings.Enabled;
        ApplySettings(updated);
    }

    private void OnToggleGrammar(object? sender, EventArgs e)
    {
        var updated = _settings.Clone();
        updated.GrammarEnabled = !_settings.GrammarEnabled;
        ApplySettings(updated);
    }

    private void OnOpenSettings(object? sender, EventArgs e)
    {
        if (_settingsForm != null)
        {
            _settingsForm.Activate();
            return;
        }
        using var form = new SettingsForm(_settings);
        _settingsForm = form;
        try
        {
            if (form.ShowDialog() == DialogResult.OK)
            {
                ApplySettings(form.Settings);
            }
        }
        finally
        {
            _settingsForm = null;
        }
    }

    private void ApplySettings(AppSettings updated)
    {
        var previous = _settings;
        _settings = updated;
        SaveSettings();
        _controller.UpdateSettings(updated);
        _enabledItem.Checked = updated.Enabled;
        _grammarItem.Checked = updated.GrammarEnabled;
        if (previous.StartWithWindows != updated.StartWithWindows)
        {
            Autostart.Apply(updated.StartWithWindows);
        }
        var added = updated.Languages.Except(previous.Languages).ToList();
        if (added.Count > 0)
        {
            _ = EnsureDictionariesAsync(added, onlyMissing: true);
        }
        _dictionaries.Preload(updated.Languages);
        if (updated.GrammarEnabled && !previous.GrammarEnabled)
        {
            _ = EnableGrammarAsync(askBeforeDownload: true);
        }
        else if (!updated.GrammarEnabled && previous.GrammarEnabled)
        {
            _grammar.Stop();
        }
        else if (updated.GrammarEnabled && previous.LanguageToolMemoryMb != updated.LanguageToolMemoryMb)
        {
            _grammar.Stop();
            _ = EnableGrammarAsync(askBeforeDownload: false);
        }
        UpdateTrayText();
    }

    private async void OnUpdateDictionaries(object? sender, EventArgs e)
    {
        try
        {
            if (await EnsureDictionariesAsync(_settings.Languages, onlyMissing: false))
            {
                ShowBalloon("Dictionaries updated", string.Join(", ", _settings.Languages));
            }
        }
        catch (Exception ex)
        {
            Log.Error("Dictionary update failed", ex);
        }
    }

    private void OnOpenDataFolder(object? sender, EventArgs e)
    {
        Directory.CreateDirectory(AppPaths.DataRoot);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppPaths.DataRoot}\"") { UseShellExecute = true });
    }

    private void OnExitSignaled(object? state, bool timedOut)
    {
        try
        {
            _popup.BeginInvoke(new Action(OnExitRequested));
        }
        catch (InvalidOperationException)
        {
            // The window is already gone, so the application is exiting anyway.
        }
    }

    private void OnExitRequested()
    {
        Log.Info("Exit requested by another process");
        OnExit(null, EventArgs.Empty);
    }

    private void OnExit(object? sender, EventArgs e)
    {
        if (_exiting)
        {
            return;
        }
        _exiting = true;
        _tray.Visible = false;
        _controller.Dispose();
        _grammar.Dispose();
        ExitThread();
    }

    private void SaveSettings()
    {
        try
        {
            _settings.Save(AppPaths.SettingsFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Failed to save settings", ex);
        }
    }

    // NotifyIcon text is limited to 63 characters on older runtimes.
    private void UpdateTrayText()
    {
        if (_exiting)
        {
            return;
        }
        var state = _settings.Enabled ? (_controller.CurrentLanguage ?? "—") : "off";
        var grammar = !_settings.GrammarEnabled ? "off" : _grammar.IsReady ? "on" : _grammar.IsStarting ? "starting…" : "error";
        var text = $"Sufler: {state}; grammar: {grammar}";
        _tray.Text = text.Length > 63 ? text[..63] : text;
    }

    private static void ShowMessage(string text, MessageBoxIcon icon)
    {
        MessageBox.Show(text, "Sufler", MessageBoxButtons.OK, icon);
    }

    private void ShowBalloon(string title, string text)
    {
        _tray.ShowBalloonTip(5000, title, text, ToolTipIcon.Info);
    }
}
