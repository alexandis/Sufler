using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Sufler.Core;

namespace Sufler.UI;

internal sealed class SettingsForm : Form
{
    private readonly NumericUpDown _delay = Number(50, 5000, 50);
    private readonly NumericUpDown _minLength = Number(1, 20, 1);
    private readonly NumericUpDown _maxSuggestions = Number(1, 12, 1);
    private readonly NumericUpDown _fontSize = Number(7, 32, 1);
    private readonly CheckBox _addSpace = Check("Add a space after the chosen word");
    private readonly CheckBox _correctPrevious = Check("Suggest corrections for the word just typed");
    private readonly ComboBox _insertMethod = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
    private readonly CheckBox _uiAutomation = Check("Read text and caret position via UI Automation");
    private readonly CheckBox _autostart = Check("Start with Windows");
    private readonly CheckBox _grammar = Check("Check grammar (LanguageTool, offline)");
    private readonly NumericUpDown _memory = Number(256, 8192, 128);
    private readonly CheckedListBox _languages = new() { CheckOnClick = true, IntegralHeight = false, Width = 320, Height = 150 };
    private readonly TextBox _excluded = ProcessList();
    private readonly TextBox _clipboardProcesses = ProcessList();

    public SettingsForm(AppSettings settings)
    {
        Settings = settings.Clone();
        Text = "Sufler — Settings";
        Icon = AppIcons.Window;
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _insertMethod.Items.AddRange(["Simulated typing (Unicode)", "Clipboard (Ctrl+V)"]);
        foreach (var language in LanguageCatalog.All)
        {
            _languages.Items.Add(new LanguageItem(language));
        }
        BuildLayout();
        LoadValues();
    }

    public AppSettings Settings { get; }

    private static NumericUpDown Number(int minimum, int maximum, int increment)
    {
        return new NumericUpDown { Minimum = minimum, Maximum = maximum, Increment = increment, Width = 90 };
    }

    private static TextBox ProcessList()
    {
        return new TextBox { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Width = 320, Height = 80 };
    }

    private static CheckBox Check(string text)
    {
        return new CheckBox { Text = text, AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    }

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(12),
            Dock = DockStyle.Fill
        };
        AddRow(layout, "Delay before showing, ms", _delay);
        AddRow(layout, "Minimum word length", _minLength);
        AddRow(layout, "Number of suggestions", _maxSuggestions);
        AddRow(layout, "Suggestion font size", _fontSize);
        AddWide(layout, _addSpace);
        AddWide(layout, _correctPrevious);
        AddRow(layout, "Insert method", _insertMethod);
        AddWide(layout, _uiAutomation);
        AddWide(layout, _autostart);
        AddWide(layout, _grammar);
        AddRow(layout, "LanguageTool memory, MB", _memory);
        AddRow(layout, "Languages (dictionaries)", _languages);
        AddRow(layout, "Disabled in programs\n(process name, one per line)", _excluded);
        AddRow(layout, "Insert via clipboard in programs\n(process name, one per line)", _clipboardProcesses);
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        ok.Click += (_, _) => SaveValues();
        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 0, 0)
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        layout.Controls.Add(buttons, 0, layout.RowCount);
        layout.SetColumnSpan(buttons, 2);
        Controls.Add(layout);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private static void AddRow(TableLayoutPanel layout, string caption, Control control)
    {
        var label = new Label
        {
            Text = caption,
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Top,
            Margin = new Padding(3, 6, 12, 3)
        };
        var row = layout.RowCount++;
        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private static void AddWide(TableLayoutPanel layout, Control control)
    {
        var row = layout.RowCount++;
        layout.Controls.Add(control, 0, row);
        layout.SetColumnSpan(control, 2);
    }

    private void LoadValues()
    {
        _delay.Value = Settings.DelayMs;
        _minLength.Value = Settings.MinWordLength;
        _maxSuggestions.Value = Settings.MaxSuggestions;
        _fontSize.Value = (decimal)Math.Round(Settings.FontSize);
        _addSpace.Checked = Settings.AddSpaceAfterCompletion;
        _correctPrevious.Checked = Settings.CorrectPreviousWord;
        _insertMethod.SelectedIndex = Settings.InsertMethod == InsertMethod.Clipboard ? 1 : 0;
        _uiAutomation.Checked = Settings.UseUiAutomation;
        _autostart.Checked = Settings.StartWithWindows;
        _grammar.Checked = Settings.GrammarEnabled;
        _memory.Value = Settings.LanguageToolMemoryMb;
        for (var i = 0; i < _languages.Items.Count; i++)
        {
            var item = (LanguageItem)_languages.Items[i];
            _languages.SetItemChecked(i, Settings.Languages.Contains(item.Language.Code));
        }
        _excluded.Text = string.Join(Environment.NewLine, Settings.ExcludedProcesses);
        _clipboardProcesses.Text = string.Join(Environment.NewLine, Settings.ClipboardProcesses);
    }

    private void SaveValues()
    {
        Settings.DelayMs = (int)_delay.Value;
        Settings.MinWordLength = (int)_minLength.Value;
        Settings.MaxSuggestions = (int)_maxSuggestions.Value;
        Settings.FontSize = (float)_fontSize.Value;
        Settings.AddSpaceAfterCompletion = _addSpace.Checked;
        Settings.CorrectPreviousWord = _correctPrevious.Checked;
        Settings.InsertMethod = _insertMethod.SelectedIndex == 1 ? InsertMethod.Clipboard : InsertMethod.Unicode;
        Settings.UseUiAutomation = _uiAutomation.Checked;
        Settings.StartWithWindows = _autostart.Checked;
        Settings.GrammarEnabled = _grammar.Checked;
        Settings.LanguageToolMemoryMb = (int)_memory.Value;
        Settings.Languages = _languages.CheckedItems.Cast<LanguageItem>().Select(item => item.Language.Code).ToList();
        Settings.ExcludedProcesses = _excluded.Lines.ToList();
        Settings.ClipboardProcesses = _clipboardProcesses.Lines.ToList();
        Settings.Normalize();
    }

    private sealed record LanguageItem(LanguageInfo Language)
    {
        public override string ToString()
        {
            return $"{Language.DisplayName} ({Language.Code})";
        }
    }
}
