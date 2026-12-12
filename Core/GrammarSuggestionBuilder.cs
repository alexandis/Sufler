using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Sufler.Core;

public sealed record GrammarSuggestions(List<Suggestion> Items, List<string> Keys)
{
    public static readonly GrammarSuggestions Empty = new([], []);
}

// Turns LanguageTool findings for the whole paragraph into replacements.
public static class GrammarSuggestionBuilder
{
    private const int ReplacementsPerMatch = 3;
    private const int KeyContextLength = 12;
    private const int MaxPreviewLength = 90;

    // onlyNewFindings: return nothing unless at least one finding has not been shown before.
    // focusOnWord: list only findings that overlap the word at the caret.
    public static GrammarSuggestions Build
    (
        SuggestionContext context,
        IReadOnlyList<GrammarMatch> matches,
        int maxSuggestions,
        GrammarMemory memory,
        bool onlyNewFindings,
        bool focusOnWord
    )
    {
        var text = context.Text;
        var reliableFrom = context.StartsAtWordBoundary ? 0 : context.FirstWordEnd;
        var findings = matches
            .Where(match => IsUsable(match, text.Length) && match.Offset >= reliableFrom)
            .Select(match => (Match: match, Key: KeyOf(text, match)))
            .Where(finding => !memory.IsDismissed(finding.Key))
            .Where(finding => !focusOnWord || Overlaps(finding.Match, context.WordStart, context.WordEnd))
            .ToList();
        if (findings.Count == 0 || (onlyNewFindings && findings.All(finding => memory.WasShown(finding.Key))))
        {
            return GrammarSuggestions.Empty;
        }
        var items = new List<Suggestion>();
        if (findings.Count > 1)
        {
            items.Add(FixAll(text, context.Caret, findings.Select(finding => finding.Match).ToList()));
        }
        var ordered = findings
            .OrderBy(finding => Priority(finding.Match, context))
            .ThenBy(finding => Math.Abs(finding.Match.Offset - context.Caret))
            .ToList();
        var keys = new List<string>();
        foreach (var (match, key) in ordered)
        {
            if (items.Count >= maxSuggestions)
            {
                break;
            }
            keys.Add(key);
            var original = text.Substring(match.Offset, match.Length);
            foreach (var replacement in match.Replacements.Take(ReplacementsPerMatch))
            {
                if (items.Count >= maxSuggestions)
                {
                    break;
                }
                if (string.Equals(replacement, original, StringComparison.Ordinal))
                {
                    continue;
                }
                var display = $"{Visible(original)} → {Visible(replacement)}";
                var end = match.Offset + match.Length;
                var suggestion = new Suggestion(display, Hint(match), SuggestionKind.Grammar, match.Offset, end, replacement)
                {
                    CaretToEnd = false
                };
                items.Add(suggestion);
            }
        }
        if (findings.Count > 1)
        {
            // "Fix all" also covers findings that did not fit into the list.
            keys = findings.Select(finding => finding.Key).ToList();
        }
        return new GrammarSuggestions(items, keys);
    }

    private static bool IsUsable(GrammarMatch match, int textLength)
    {
        return match.Offset >= 0
            && match.Length >= 0
            && match.Offset + match.Length <= textLength
            && match.Replacements.Count > 0;
    }

    // Stable while the user keeps typing elsewhere: rule, flagged text and the text right before it.
    private static string KeyOf(string text, GrammarMatch match)
    {
        var contextStart = Math.Max(0, match.Offset - KeyContextLength);
        var before = text[contextStart..match.Offset];
        return $"{match.RuleId}|{text.Substring(match.Offset, match.Length)}|{before}";
    }

    private static bool Overlaps(GrammarMatch match, int start, int end)
    {
        return match.Offset <= end && match.Offset + match.Length >= start;
    }

    private static int Priority(GrammarMatch match, SuggestionContext context)
    {
        if (context.Kind != ContextKind.None && Overlaps(match, context.WordStart, context.WordEnd))
        {
            return 0;
        }
        return Overlaps(match, context.SentenceStart, context.SentenceEnd) ? 1 : 2;
    }

    // The caret keeps its place between the fixes: it shifts by the fixes before it.
    private static Suggestion FixAll(string text, int caret, List<GrammarMatch> matches)
    {
        var sorted = matches.OrderBy(match => match.Offset).ToList();
        var start = sorted[0].Offset;
        var end = sorted.Max(match => match.Offset + match.Length);
        var builder = new StringBuilder();
        var position = start;
        var applied = 0;
        var shift = 0;
        int? caretInsideFix = null;
        foreach (var match in sorted)
        {
            if (match.Offset < position)
            {
                continue;
            }
            var replacement = match.Replacements[0];
            builder.Append(text, position, match.Offset - position);
            builder.Append(replacement);
            if (match.Offset + match.Length <= caret)
            {
                shift += replacement.Length - match.Length;
            }
            else if (match.Offset < caret)
            {
                caretInsideFix = match.Offset + shift + replacement.Length;
            }
            position = match.Offset + match.Length;
            applied++;
        }
        builder.Append(text, position, end - position);
        var corrected = builder.ToString();
        return new Suggestion(Preview(corrected), $"Fix all ({applied})", SuggestionKind.Grammar, start, end, corrected)
        {
            CaretToEnd = false,
            CaretAfter = caretInsideFix ?? caret + shift
        };
    }

    private static string Preview(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= MaxPreviewLength ? trimmed : trimmed[..MaxPreviewLength] + "…";
    }

    private static string Visible(string text)
    {
        if (text.Length == 0)
        {
            return "∅";
        }
        return string.IsNullOrWhiteSpace(text) ? new string('\u2423', text.Length) : text;
    }

    private static string Hint(GrammarMatch match)
    {
        return string.IsNullOrWhiteSpace(match.ShortMessage) ? match.Message : match.ShortMessage;
    }
}
