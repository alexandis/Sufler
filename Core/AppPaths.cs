using System;
using System.IO;

namespace Sufler.Core;

public static class AppPaths
{
    public static string DataRoot { get; } = Path.Combine
    (
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Sufler"
    );

    public static string DictionariesDir => Path.Combine(DataRoot, "dictionaries");

    public static string LanguageToolDir => Path.Combine(DataRoot, "languagetool");

    public static string JavaDir => Path.Combine(DataRoot, "jre");

    public static string DownloadsDir => Path.Combine(DataRoot, "downloads");

    public static string SettingsFile => Path.Combine(DataRoot, "settings.json");

    public static string LogFile => Path.Combine(DataRoot, "sufler.log");
}
