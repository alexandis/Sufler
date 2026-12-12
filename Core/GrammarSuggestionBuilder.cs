using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Sufler.Core;

// Turns LanguageTool matches into sentence replacements.
public static class GrammarSuggestionBuilder
{
    private const int ReplacementsPerMatch = 3;

    public static List<Suggestion> Build(SuggestionContext context, IReadOnlyList<GrammarMatch> matches, int maxSuggestions)
    {
        var sentence = context.Sentence;
        var usable = matches
            .Where(match => IsUsable(match, sentence.Length))
            .OrderBy(match => match.Offset)
            .ToList();
        var result = new List<Suggestion>();
        if (usable.Count > 1)
        {
            var corrected = ApplyAll(sentence, usable);
            if (!string.Equals(corrected, sentence, StringComparison.Ordinal))
            {
                var hint = $"Виправити все ({usable.Count})";
                result.Add(new Suggestion(corrected.Trim(), hint, SuggestionKind.Grammar, context.SentenceStart, sentence, corrected));
            }
        }
        foreach (var match in usable)
        {
            var original = sentence.Substring(match.Offset, match.Length);
            foreach (var replacement in match.Replacements.Take(ReplacementsPerMatch))
            {
                if (result.Count >= maxSuggestions)
                {
                    return result;
                }
                if (string.Equals(replacement, original, StringComparison.Ordinal))
                {
                    continue;
                }
                var corrected = string.Concat(sentence.AsSpan(0, match.Offset), replacement, sentence.AsSpan(match.Offset + match.Length));
                var display = $"{Visible(original)} → {Visible(replacement)}";
                result.Add(new Suggestion(display, Hint(match), SuggestionKind.Grammar, context.SentenceStart, sentence, corrected));
            }
        }
        return result;
    }

    private static bool IsUsable(GrammarMatch match, int sentenceLength)
    {
        return match.Offset >= 0
            && match.Length >= 0
            && match.Offset + match.Length <= sentenceLength
            && match.Replacements.Count > 0;
    }

    private static string ApplyAll(string sentence, List<GrammarMatch> matches)
    {
        var builder = new StringBuilder(sentence.Length + 16);
        var position = 0;
        foreach (var match in matches)
        {
            if (match.Offset < position)
            {
                continue;
            }
            builder.Append(sentence, position, match.Offset - position);
            builder.Append(match.Replacements[0]);
            position = match.Offset + match.Length;
        }
        builder.Append(sentence, position, sentence.Length - position);
        return builder.ToString();
    }

    private static string Visible(string text)
    {
        if (text.Length == 0)
        {
            return "∅";
        }
        return string.IsNullOrWhiteSpace(text) ? new string('␣', text.Length) : text;
    }

    private static string Hint(GrammarMatch match)
    {
        return string.IsNullOrWhiteSpace(match.ShortMessage) ? match.Message : match.ShortMessage;
    }
}
