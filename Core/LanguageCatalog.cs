using System;
using System.Collections.Generic;
using System.Linq;

namespace Sufler.Core;

public sealed record LanguageInfo(string Code, string DisplayName, string HunspellPath, string LanguageToolCode, Script Script)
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
        new("uk", "Ukrainian", "uk_UA/uk_UA", "uk-UA", Script.Cyrillic),
        new("en", "English (US)", "en/en_US", "en-US", Script.Latin),
        new("es", "Spanish", "es/es_ES", "es", Script.Latin),
        new("ru", "Russian", "ru_RU/ru_RU", "ru-RU", Script.Cyrillic),
        new("de", "German", "de/de_DE_frami", "de-DE", Script.Latin),
        new("pl", "Polish", "pl_PL/pl_PL", "pl-PL", Script.Latin),
        new("it", "Italian", "it_IT/it_IT", "it", Script.Latin),
        new("pt", "Portuguese", "pt_PT/pt_PT", "pt-PT", Script.Latin)
    ];

    public static LanguageInfo? Find(string code)
    {
        return All.FirstOrDefault(language => string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase));
    }
}
