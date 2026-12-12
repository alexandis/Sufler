using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Sufler.Core;
using Sufler.Grammar;
using Sufler.Input;
using Sufler.Native;
using Sufler.UI;

namespace Sufler.Services;

// Watches keystrokes system-wide, mirrors the text before the caret, asks the engines
// for suggestions after a pause and applies the chosen one by typing into the focused window.
internal sealed class TypingController : IDisposable
{
    private static readonly string[] UnknownSentenceStartRules = ["UPPERCASE_SENTENCE_START"];

    private readonly DictionaryManager _dictionaries;
    private readonly GrammarService _grammar;
    private readonly SuggestionPopup _popup;
    private readonly KeyboardHook _keyboardHook = new();
    private readonly MouseHook _mouseHook = new();
    private readonly ForegroundWatcher _foregroundWatcher = new();
    private readonly KeyTranslator _translator = new();
    private readonly TextBuffer _buffer = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly HashSet<uint> _swallowedKeyUps = [];
    private readonly Dictionary<uint, string> _processNames = [];
    private readonly Dictionary<string, char> _apostropheStyles = new(StringComparer.Ordinal);
    private readonly int _ownProcessId = Environment.ProcessId;
    private AppSettings _settings;
    private IntPtr _foregroundWindow;
    private IntPtr _focusWindow;
    private IntPtr _layout;
    private string? _language;
    private bool _targetExcluded;
    private string? _targetProcessName;
    private bool _capsLock;
    private bool _capsHeld;
    private char? _pendingDeadKey;
    private bool _autoSpacePending;
    private CancellationTokenSource? _requestCancellation;
    private IReadOnlyList<Suggestion> _items = [];
    private int _itemsVersion = -1;

    public TypingController(AppSettings settings, DictionaryManager dictionaries, GrammarService grammar, SuggestionPopup popup)
    {
        _settings = settings;
        _dictionaries = dictionaries;
        _grammar = grammar;
        _popup = popup;
        _popup.FontSizePoints = settings.FontSize;
        _popup.ItemChosen += Accept;
        _capsLock = Control.IsKeyLocked(Keys.CapsLock);
        _timer.Tick += OnTimerTick;
        _keyboardHook.Handler = OnKey;
        _mouseHook.ButtonDown = OnMouseButtonDown;
        _foregroundWatcher.Changed = OnForegroundChanged;
    }

    // Language code (or null) and raw keyboard layout of the focused window.
    public event Action<string?, IntPtr>? LanguageChanged;

    public string? CurrentLanguage => _language;

    public void Start()
    {
        _keyboardHook.Install();
        _mouseHook.Install();
        _foregroundWatcher.Install();
    }

    public void UpdateSettings(AppSettings settings)
    {
        _settings = settings;
        _popup.FontSizePoints = settings.FontSize;
        // Forces language and exclusion checks to be redone on the next key press.
        _layout = IntPtr.Zero;
        _foregroundWindow = IntPtr.Zero;
        ResetBuffer(false);
    }

    public void Dispose()
    {
        _keyboardHook.Dispose();
        _mouseHook.Dispose();
        _foregroundWatcher.Dispose();
        _timer.Dispose();
        _requestCancellation?.Cancel();
    }

    private bool OnKey(KeyEvent key)
    {
        if (key.ExtraInfo == InputInjector.Signature)
        {
            return false;
        }
        if (!key.IsDown)
        {
            if (key.VirtualKey == VirtualKeys.Capital)
            {
                _capsHeld = false;
            }
            return _swallowedKeyUps.Remove(key.VirtualKey);
        }
        if (key.VirtualKey == VirtualKeys.Capital)
        {
            if (!_capsHeld)
            {
                _capsLock = !_capsLock;
            }
            _capsHeld = true;
            return false;
        }
        if (!_settings.Enabled)
        {
            return false;
        }
        RefreshTarget();
        if (_targetExcluded)
        {
            HidePopup();
            return false;
        }
        var modifiers = Modifiers.Capture(_capsLock);
        if (_popup.Visible && HandlePopupKey(key.VirtualKey, modifiers))
        {
            _swallowedKeyUps.Add(key.VirtualKey);
            return true;
        }
        if (HandleTypingKey(key, modifiers))
        {
            _swallowedKeyUps.Add(key.VirtualKey);
            return true;
        }
        return false;
    }

    private bool HandlePopupKey(uint virtualKey, Modifiers modifiers)
    {
        if (modifiers.IsShortcut)
        {
            return false;
        }
        switch (virtualKey)
        {
            case VirtualKeys.Tab:
                _popup.MoveSelection(modifiers.Shift ? -1 : 1);
                return true;
            case VirtualKeys.Down when _popup.HasSelection:
                _popup.MoveSelection(1);
                return true;
            case VirtualKeys.Up when _popup.HasSelection:
                _popup.MoveSelection(-1);
                return true;
            case VirtualKeys.Return when _popup.HasSelection && !modifiers.Shift:
                var index = _popup.SelectedIndex;
                // Typing from inside the hook callback is not safe; do it right after.
                Post(() => Accept(index));
                return true;
            case VirtualKeys.Escape:
                CancelPending();
                HidePopup();
                return true;
            default:
                return false;
        }
    }

    // Returns true when the key must be swallowed.
    private bool HandleTypingKey(KeyEvent key, Modifiers modifiers)
    {
        var virtualKey = key.VirtualKey;
        if (Modifiers.IsModifierKey(virtualKey))
        {
            return false;
        }
        switch (virtualKey)
        {
            case VirtualKeys.Back:
                if (modifiers.IsShortcut)
                {
                    ResetBuffer(false);
                    return false;
                }
                _pendingDeadKey = null;
                _autoSpacePending = false;
                _buffer.Backspace();
                ScheduleSuggestions();
                return false;
            case VirtualKeys.Return:
                ResetBuffer(true);
                return false;
            case VirtualKeys.Escape:
                CancelPending();
                HidePopup();
                return false;
            case VirtualKeys.Delete:
                // Deletes text after the caret: the text before it is unchanged.
                return false;
            case VirtualKeys.Packet:
                // Characters injected by other software (on-screen keyboards etc.) carry the code in the scan code.
                var injected = (char)key.ScanCode;
                return !char.IsControl(injected) && HandleText(injected.ToString());
            case VirtualKeys.Tab:
            case VirtualKeys.Insert:
            case VirtualKeys.Apps:
            case VirtualKeys.ProcessKey:
            case >= VirtualKeys.Prior and <= VirtualKeys.Down:
            case >= VirtualKeys.F1 and <= VirtualKeys.F24:
                ResetBuffer(false);
                return false;
        }
        if (modifiers.IsShortcut)
        {
            ResetBuffer(false);
            return false;
        }
        var translation = _translator.Translate(virtualKey, key.ScanCode, modifiers, _layout);
        switch (translation.Kind)
        {
            case KeyTranslationKind.DeadKey:
                if (_pendingDeadKey != null)
                {
                    ResetBuffer(false);
                    return false;
                }
                _pendingDeadKey = translation.DeadChar;
                CancelPending();
                HidePopup();
                return false;
            case KeyTranslationKind.Text:
                return HandleText(translation.Text);
            default:
                return false;
        }
    }

    private bool HandleText(string text)
    {
        if (_pendingDeadKey is char deadKey)
        {
            _pendingDeadKey = null;
            var composed = DeadKeyComposer.Compose(deadKey, text);
            if (composed == null)
            {
                ResetBuffer(false);
                return false;
            }
            text = composed;
        }
        if (_autoSpacePending && TextRules.IsClosingPunctuation(text) && _buffer.Text.EndsWith(' '))
        {
            // "word |" + "," becomes "word, |": the automatic space moves after the punctuation.
            _autoSpacePending = false;
            var replacement = text + " ";
            _buffer.Backspace();
            _buffer.Append(replacement);
            Post(() => InputInjector.Type(new EditPlan(1, replacement)));
            ScheduleSuggestions();
            return true;
        }
        _autoSpacePending = false;
        RememberApostrophe(text);
        _buffer.Append(text);
        ScheduleSuggestions();
        return false;
    }

    private void OnForegroundChanged(IntPtr window)
    {
        if (window != _foregroundWindow && (_buffer.Length > 0 || _popup.Visible))
        {
            ResetBuffer(false);
        }
    }

    private void OnMouseButtonDown(Point point)
    {
        if (_popup.Visible && _popup.Bounds.Contains(point))
        {
            return;
        }
        if (_buffer.Length > 0 || _popup.Visible || _pendingDeadKey != null)
        {
            Post(() => ResetBuffer(false));
        }
    }

    private async void OnTimerTick(object? sender, EventArgs e)
    {
        _timer.Stop();
        try
        {
            await RequestSuggestionsAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Log.Error("Suggestion request failed", ex);
        }
    }

    private async Task RequestSuggestionsAsync()
    {
        var language = _language;
        if (!_settings.Enabled || _targetExcluded || language == null)
        {
            return;
        }
        var version = _buffer.Version;
        var context = SuggestionContext.Analyze(_buffer.Text, _buffer.StartsAtParagraph);
        if (context.Kind == ContextKind.None)
        {
            return;
        }
        _requestCancellation?.Cancel();
        _requestCancellation = new CancellationTokenSource();
        var token = _requestCancellation.Token;
        var dictionary = _dictionaries.TryGet(language);
        var options = new SuggestionOptions
        (
            _settings.MaxSuggestions,
            _settings.MinWordLength,
            _settings.AddSpaceAfterCompletion,
            _apostropheStyles.GetValueOrDefault(language, TextRules.AsciiApostrophe)
        );
        IReadOnlyList<Suggestion> items = [];
        if (context.Kind == ContextKind.InWord)
        {
            if (dictionary != null)
            {
                items = await Task.Run(() => SuggestionEngine.ForCurrentWord(context, dictionary, options, token), token);
            }
        }
        else if (_settings.GrammarEnabled && _grammar.IsReady && context.SentenceWordCount >= 2)
        {
            var grammarLanguage = LanguageCatalog.Find(language)?.LanguageToolCode ?? language;
            var disabledRules = context.SentenceStartIsKnown ? Array.Empty<string>() : UnknownSentenceStartRules;
            var matches = await _grammar.CheckAsync(context.Sentence, grammarLanguage, disabledRules, token);
            items = GrammarSuggestionBuilder.Build(context, matches, _settings.MaxSuggestions);
        }
        else if (_settings.CorrectPreviousWord && dictionary != null)
        {
            items = await Task.Run(() => SuggestionEngine.ForPreviousWord(context, dictionary, options, token), token);
        }
        if (items.Count == 0 || token.IsCancellationRequested || version != _buffer.Version)
        {
            return;
        }
        var caret = await CaretLocator.LocateAsync(_foregroundWindow, _settings.UseUiAutomationForCaret);
        if (token.IsCancellationRequested || version != _buffer.Version)
        {
            return;
        }
        // Without a known caret the list appears under the mouse pointer.
        var anchor = caret ?? new Rectangle(Cursor.Position, new Size(1, 20));
        _items = items;
        _itemsVersion = version;
        _popup.ShowItems(items, anchor);
    }

    private void Accept(int index)
    {
        if (index < 0 || index >= _items.Count || _itemsVersion != _buffer.Version)
        {
            HidePopup();
            return;
        }
        var item = _items[index];
        HidePopup();
        var text = _buffer.Text;
        if (item.ReplaceStart > text.Length
            || !string.Equals(text[item.ReplaceStart..], item.OldText, StringComparison.Ordinal))
        {
            return;
        }
        var plan = EditPlan.Create(item.OldText, item.NewText);
        _buffer.ReplaceTail(item.ReplaceStart, item.NewText);
        _autoSpacePending = item.EndsWithAutoSpace;
        if (UseClipboard() && plan.Insert.Length > 0)
        {
            _ = ClipboardPaster.PasteAsync(plan);
        }
        else
        {
            InputInjector.Type(plan);
        }
    }

    private bool UseClipboard()
    {
        if (_settings.InsertMethod == InsertMethod.Clipboard)
        {
            return true;
        }
        return ContainsProcess(_settings.ClipboardProcesses, _targetProcessName);
    }

    private void RefreshTarget()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        var threadId = NativeMethods.GetWindowThreadProcessId(foreground, out var processId);
        var info = new NativeMethods.GUITHREADINFO { cbSize = Marshal.SizeOf<NativeMethods.GUITHREADINFO>() };
        var focus = foreground;
        if (NativeMethods.GetGUIThreadInfo(threadId, ref info) && info.hwndFocus != IntPtr.Zero)
        {
            focus = info.hwndFocus;
        }
        if (foreground != _foregroundWindow || focus != _focusWindow)
        {
            _foregroundWindow = foreground;
            _focusWindow = focus;
            ResetBuffer(false);
            _targetProcessName = GetProcessName(processId);
            _targetExcluded = IsExcluded(processId, focus);
        }
        var focusThread = focus == foreground ? threadId : NativeMethods.GetWindowThreadProcessId(focus, out _);
        var layout = NativeMethods.GetKeyboardLayout(focusThread);
        if (layout != _layout)
        {
            _layout = layout;
            var language = KeyboardLayouts.ResolveLanguage(layout, _settings);
            _language = language;
            // Subscribers may do slow work (tray icon updates); keep it out of the hook callback.
            Post(() => LanguageChanged?.Invoke(language, layout));
        }
    }

    private bool IsExcluded(uint processId, IntPtr focus)
    {
        if (processId == _ownProcessId || IsPasswordField(focus))
        {
            return true;
        }
        return ContainsProcess(_settings.ExcludedProcesses, _targetProcessName);
    }

    private static bool ContainsProcess(List<string> processes, string? name)
    {
        if (name == null)
        {
            return false;
        }
        return processes.Exists(process => string.Equals(process, name, StringComparison.OrdinalIgnoreCase));
    }

    private string? GetProcessName(uint processId)
    {
        if (_processNames.TryGetValue(processId, out var cached))
        {
            return cached;
        }
        try
        {
            using var process = Process.GetProcessById((int)processId);
            var name = process.ProcessName;
            if (_processNames.Count > 200)
            {
                _processNames.Clear();
            }
            _processNames[processId] = name;
            return name;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // Classic Win32 / WinForms password boxes only; browsers and other frameworks do not expose this.
    private static bool IsPasswordField(IntPtr window)
    {
        if (window == IntPtr.Zero)
        {
            return false;
        }
        var className = new StringBuilder(256);
        var length = NativeMethods.GetClassName(window, className, className.Capacity);
        if (length <= 0 || className.ToString().IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return false;
        }
        var style = NativeMethods.GetWindowLongPtr(window, NativeMethods.GWL_STYLE).ToInt64();
        return (style & NativeMethods.ES_PASSWORD) != 0;
    }

    private void RememberApostrophe(string text)
    {
        if (_language != null && text.Length == 1 && TextRules.IsApostrophe(text[0]))
        {
            _apostropheStyles[_language] = text[0];
        }
    }

    private void ScheduleSuggestions()
    {
        CancelPending();
        HidePopup();
        if (_settings.Enabled)
        {
            _timer.Interval = _settings.DelayMs;
            _timer.Start();
        }
    }

    private void ResetBuffer(bool paragraphStart)
    {
        _buffer.Reset(paragraphStart);
        _pendingDeadKey = null;
        _autoSpacePending = false;
        CancelPending();
        HidePopup();
    }

    private void CancelPending()
    {
        _timer.Stop();
        _requestCancellation?.Cancel();
        _requestCancellation = null;
    }

    private void HidePopup()
    {
        if (_popup.Visible)
        {
            _popup.Hide();
        }
        _items = [];
        _itemsVersion = -1;
    }

    private void Post(Action action)
    {
        _popup.BeginInvoke(action);
    }
}
