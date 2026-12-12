namespace Sufler.Core;

public enum SuggestionKind
{
    Completion,
    Correction,
    Grammar
}

// Choosing a suggestion replaces Text[Start..End] of the analyzed snapshot with NewText.
public sealed record Suggestion(string Display, string Hint, SuggestionKind Kind, int Start, int End, string NewText)
{
    public bool EndsWithAutoSpace { get; init; }

    // Word replacements leave the caret after the new word; grammar fixes keep it where it was.
    public bool CaretToEnd { get; init; } = true;

    // Exact caret position in the new text, for replacements that combine several fixes.
    public int? CaretAfter { get; init; }
}

// IncludeAlternatives: also offer similar words for a correctly spelled word (the user clicked on it).
public sealed record SuggestionOptions
(
    int MaxSuggestions,
    int MinWordLength,
    bool AddSpace,
    char ApostropheStyle,
    bool IncludeAlternatives
);
