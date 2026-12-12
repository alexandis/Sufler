using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Sufler.Core;

public static class SuggestionEngine
{
    private const int CandidateLimit = 80;
    private const int MinCorrectionSlots = 2;
    private const int ConfidentCompletions = 3;
    private const int MaxTrailingForPreviousWord = 3;

    // Completions and corrections for the whole word the caret touches.
    public static List<Suggestion> ForCurrentWord
    (
        SuggestionContext context,
        LanguageDictionary dictionary,
        SuggestionOptions options,
        CancellationToken token
    )
    {
        var word = context.Word;
        if (context.Kind != ContextKind.InWord || word.Length < options.MinWordLength || word.Any(char.IsDigit))
        {
            return [];
        }
        if (context.WordIsInToken || !context.WordStartIsKnown)
        {
            return [];
        }
        var start = context.WordStart;
        var fragment = word;
        var completions = Complete(fragment, dictionary, token, out var exactPrefixMatches);
        if (completions.Count == 0 && context.WordHasHyphen && context.WordEnd == context.Caret)
        {
            // No known compound starts like this: complete only the part after the last hyphen.
            var hyphen = word.LastIndexOf('-');
            fragment = word[(hyphen + 1)..];
            start += hyphen + 1;
            if (fragment.Length < options.MinWordLength)
            {
                return [];
            }
            completions = Complete(fragment, dictionary, token, out exactPrefixMatches);
        }
        var corrections = new List<string>();
        var wantCorrections = options.IncludeAlternatives || !dictionary.IsCorrect(fragment);
        if (fragment.Length >= 3 && exactPrefixMatches < ConfidentCompletions && wantCorrections)
        {
            corrections = RankCorrections(fragment, dictionary.Suggest(fragment, token), dictionary);
        }
        token.ThrowIfCancellationRequested();
        var max = options.MaxSuggestions;
        var correctionSlots = 0;
        if (corrections.Count > 0)
        {
            correctionSlots = Math.Min(corrections.Count, Math.Max(MinCorrectionSlots, max - completions.Count));
        }
        var candidates = completions
            .Take(Math.Max(0, max - correctionSlots))
            .Select(candidate => (Text: candidate, Kind: SuggestionKind.Completion))
            .Concat(corrections.Take(correctionSlots).Select(candidate => (Text: candidate, Kind: SuggestionKind.Correction)));
        var addSpace = options.AddSpace && context.WordEndsText;
        return Materialize(dictionary, options, candidates, start, context.WordEnd, fragment, string.Empty, addSpace);
    }

    // Corrections for a misspelled word that has just been finished with a space or punctuation.
    public static List<Suggestion> ForPreviousWord
    (
        SuggestionContext context,
        LanguageDictionary dictionary,
        SuggestionOptions options,
        CancellationToken token
    )
    {
        var word = context.Word;
        if (context.Kind != ContextKind.AfterWord || word.Length < 2 || word.Any(char.IsDigit))
        {
            return [];
        }
        if (context.Trailing.Length > MaxTrailingForPreviousWord || context.WordIsInToken || !context.WordStartIsKnown)
        {
            return [];
        }
        if (dictionary.IsCorrect(word))
        {
            return [];
        }
        var corrections = RankCorrections(word, dictionary.Suggest(word, token), dictionary);
        token.ThrowIfCancellationRequested();
        var candidates = corrections.Select(candidate => (Text: candidate, Kind: SuggestionKind.Correction));
        return Materialize(dictionary, options, candidates, context.WordStart, context.Caret, word, context.Trailing, false);
    }

    private static List<Suggestion> Materialize
    (
        LanguageDictionary dictionary,
        SuggestionOptions options,
        IEnumerable<(string Text, SuggestionKind Kind)> candidates,
        int start,
        int end,
        string typedWord,
        string suffix,
        bool addSpace
    )
    {
        var pattern = TextRules.DetectCase(typedWord);
        var apostrophe = TextRules.FindApostrophe(typedWord) ?? options.ApostropheStyle;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<Suggestion>();
        foreach (var (candidate, kind) in candidates)
        {
            var text = TextRules.ApplyApostropheStyle(TextRules.ApplyCase(candidate, pattern, dictionary.Culture), apostrophe);
            if (string.Equals(text, typedWord, StringComparison.Ordinal) || !seen.Add(text))
            {
                continue;
            }
            var newText = text + suffix + (addSpace ? " " : string.Empty);
            result.Add(new Suggestion(text, string.Empty, kind, start, end, newText) { EndsWithAutoSpace = addSpace });
            if (result.Count >= options.MaxSuggestions)
            {
                break;
            }
        }
        return result;
    }

    private static List<string> Complete
    (
        string fragment,
        LanguageDictionary dictionary,
        CancellationToken token,
        out int exactPrefixMatches
    )
    {
        exactPrefixMatches = 0;
        var culture = dictionary.Culture;
        var fragmentKey = TextRules.Skeleton(fragment);
        var lowerFragment = TextRules.NormalizeApostrophes(fragment).ToLower(culture);
        var scored = new List<(string Word, double Score)>();
        foreach (var candidate in dictionary.FindByPrefix(fragment, CandidateLimit))
        {
            token.ThrowIfCancellationRequested();
            var accepted = candidate.Verified ? candidate.Word : dictionary.AcceptedForm(candidate.Word);
            if (accepted == null)
            {
                continue;
            }
            var lowerCandidate = accepted.ToLower(culture);
            if (lowerCandidate == lowerFragment)
            {
                continue;
            }
            var score = Math.Log10(candidate.Count + 1) - 0.02 * (accepted.Length - fragment.Length);
            if (lowerCandidate == accepted)
            {
                score += 0.01;
            }
            if (lowerCandidate.StartsWith(lowerFragment, StringComparison.Ordinal))
            {
                exactPrefixMatches++;
                score += 1.0;
            }
            if (candidate.Key == fragmentKey)
            {
                // Same letters, different diacritics or apostrophes: most likely what the user meant.
                score += 3.0;
            }
            scored.Add((accepted, score));
        }
        // A capitalized proper-noun twin of a common word adds nothing.
        return scored
            .OrderByDescending(item => item.Score)
            .Select(item => item.Word)
            .DistinctBy(word => word.ToLower(culture))
            .ToList();
    }

    // Re-ranks Hunspell suggestions: frequent words and those sharing a longer prefix with the typo go first.
    private static List<string> RankCorrections(string word, List<string> suggestions, LanguageDictionary dictionary)
    {
        var skeleton = TextRules.Skeleton(word);
        return suggestions
            .Select((suggestion, index) => (Word: suggestion, Score: CorrectionScore(skeleton, suggestion, index, dictionary)))
            .OrderByDescending(item => item.Score)
            .Select(item => item.Word)
            .ToList();
    }

    private static double CorrectionScore(string skeleton, string suggestion, int hunspellRank, LanguageDictionary dictionary)
    {
        var frequency = Math.Log10(dictionary.GetCount(suggestion) + 1);
        var sharedPrefix = TextRules.CommonPrefixLength(skeleton, TextRules.Skeleton(suggestion));
        return frequency + 0.5 * sharedPrefix - 0.3 * hunspellRank;
    }
}
