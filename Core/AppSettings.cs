using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sufler.Core;

public enum InsertMethod
{
    Unicode,
    Clipboard
}

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public bool Enabled { get; set; } = true;

    public int DelayMs { get; set; } = 400;

    public int MinWordLength { get; set; } = 2;

    public int MaxSuggestions { get; set; } = 7;

    public float FontSize { get; set; } = 10f;

    public bool AddSpaceAfterCompletion { get; set; } = true;

    public bool CorrectPreviousWord { get; set; } = true;

    public InsertMethod InsertMethod { get; set; } = InsertMethod.Unicode;

    public bool StartWithWindows { get; set; } = true;

    // Read the text around the caret and the caret position through UI Automation.
    public bool UseUiAutomation { get; set; } = true;

    public bool GrammarEnabled { get; set; }

    public int LanguageToolMemoryMb { get; set; } = 1024;

    public List<string> Languages { get; set; } = [];

    public List<string> ExcludedProcesses { get; set; } = ["KeePass", "KeePassXC", "1Password", "Bitwarden", "mstsc"];

    // Processes where text is inserted through the clipboard even when InsertMethod is Unicode.
    public List<string> ClipboardProcesses { get; set; } = [];

    // Keys: full layout id ("00000409", "F0010409") or LANGID ("0409"); values: language codes ("es").
    public Dictionary<string, string> LayoutLanguageOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions);
                if (settings != null)
                {
                    settings.Normalize();
                    return settings;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Error("Failed to read settings", ex);
        }
        var defaults = new AppSettings();
        defaults.Normalize();
        return defaults;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
    }

    public AppSettings Clone()
    {
        var copy = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, JsonOptions), JsonOptions)!;
        copy.Normalize();
        return copy;
    }

    public void Normalize()
    {
        DelayMs = Math.Clamp(DelayMs, 50, 5000);
        MinWordLength = Math.Clamp(MinWordLength, 1, 20);
        MaxSuggestions = Math.Clamp(MaxSuggestions, 1, 12);
        FontSize = Math.Clamp(FontSize, 7f, 32f);
        LanguageToolMemoryMb = Math.Clamp(LanguageToolMemoryMb, 256, 8192);
        Languages = (Languages ?? [])
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();
        ExcludedProcesses = CleanProcessList(ExcludedProcesses);
        ClipboardProcesses = CleanProcessList(ClipboardProcesses);
        LayoutLanguageOverrides = new Dictionary<string, string>(LayoutLanguageOverrides ?? [], StringComparer.OrdinalIgnoreCase);
    }

    private static List<string> CleanProcessList(List<string>? names)
    {
        return (names ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => StripExe(name.Trim()))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // Process names are compared without the extension, as Process.ProcessName reports them.
    private static string StripExe(string name)
    {
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
