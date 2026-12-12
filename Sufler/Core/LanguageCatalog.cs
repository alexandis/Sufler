using System;
using System.Collections.Generic;
using System.Linq;

namespace Sufler.Core;

public sealed record LanguageInfo(string Code, string DisplayName, string HunspellPath, string LanguageToolCode)
{
    public string AffixUrl => LanguageCatalog.DictionaryBaseUrl + HunspellPath + ".aff";

    public string DictionaryUrl => LanguageCatalog.DictionaryBaseUrl + HunspellPath + ".dic";

    public string FrequencyUrl => $"{LanguageCatalog.FrequencyBaseUrl}{Code}/{Code}_50k.txt";
}

// Free sources: LibreOffice Hunspell dictionaries and FrequencyWords (OpenSubtitles 2018) lists.
public static class LanguageCatalog
{
    public const string DictionaryBaseUrl = "https://raw.githubusercontent.com/LibreOffice/dictionaries/master/";
    public const string FrequencyBaseUrl = "https://raw.githubusercontent.com/hermitdave/FrequencyWords/master/content/2018/";

    public static IReadOnlyList<LanguageInfo> All { get; } =
    [
        new("uk", "Українська", "uk_UA/uk_UA", "uk-UA"),
        new("en", "English (US)", "en/en_US", "en-US"),
        new("es", "Español", "es/es_ES", "es"),
        new("ru", "Русский", "ru_RU/ru_RU", "ru-RU"),
        new("de", "Deutsch", "de/de_DE_frami", "de-DE"),
        new("pl", "Polski", "pl_PL/pl_PL", "pl-PL"),
        new("it", "Italiano", "it_IT/it_IT", "it"),
        new("pt", "Português", "pt_PT/pt_PT", "pt-PT")
    ];

    public static LanguageInfo? Find(string code)
    {
        return All.FirstOrDefault(language => string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase));
    }
}
