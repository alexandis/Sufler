using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using WeCantSpell.Hunspell;

namespace Sufler.Core;

// Hunspell spelling for one language plus a prefix index built from a frequency list and Hunspell root words.
public sealed class LanguageDictionary
{
    private static readonly QueryOptions SuggestOptions = new()
    {
        MaxSuggestions = 12
    };

    private readonly WordList? _spelling;
    private readonly WordIndex _index;

    private LanguageDictionary(string language, WordList? spelling, WordIndex index)
    {
        Language = language;
        Culture = GetCulture(language);
        _spelling = spelling;
        _index = index;
    }

    public string Language { get; }

    public CultureInfo Culture { get; }

    public bool HasSpelling => _spelling != null;

    public int IndexedWordCount => _index.Count;

    public static LanguageDictionary Load(string language, string affixPath, string dictionaryPath, string? frequencyPath)
    {
        WordList? spelling = null;
        if (File.Exists(affixPath) && File.Exists(dictionaryPath))
        {
            spelling = WordList.CreateFromFiles(dictionaryPath, affixPath);
        }
        var frequency = new List<(string Word, long Count)>();
        if (frequencyPath != null && File.Exists(frequencyPath))
        {
            frequency = WordIndex.ReadFrequencyFile(frequencyPath);
        }
        var culture = GetCulture(language);
        Func<string, string?>? accept = null;
        if (spelling != null)
        {
            accept = word => AcceptedForm(spelling, word, culture);
        }
        var index = WordIndex.Build(frequency, spelling?.RootWords ?? [], accept);
        return new LanguageDictionary(language, spelling, index);
    }

    public bool IsCorrect(string word)
    {
        return _spelling == null || _spelling.Check(TextRules.NormalizeApostrophes(word));
    }

    // The spelling the dictionary accepts for a candidate (as is or capitalized), or null.
    public string? AcceptedForm(string word)
    {
        return _spelling == null ? word : AcceptedForm(_spelling, word, Culture);
    }

    public List<IndexedWord> FindByPrefix(string fragment, int limit)
    {
        return _index.FindByPrefix(TextRules.Skeleton(fragment), limit);
    }

    public long GetCount(string word)
    {
        return _index.GetCount(word);
    }

    public List<string> Suggest(string word, CancellationToken token)
    {
        if (_spelling == null)
        {
            return [];
        }
        try
        {
            return _spelling.Suggest(TextRules.NormalizeApostrophes(word), SuggestOptions, token).ToList();
        }
        catch (OperationCanceledException)
        {
            return [];
        }
    }

    private static string? AcceptedForm(WordList spelling, string word, CultureInfo culture)
    {
        if (spelling.Check(word))
        {
            return word;
        }
        var capitalized = TextRules.Capitalize(word, culture);
        if (!string.Equals(capitalized, word, StringComparison.Ordinal) && spelling.Check(capitalized))
        {
            return capitalized;
        }
        return null;
    }

    private static CultureInfo GetCulture(string language)
    {
        try
        {
            return CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
