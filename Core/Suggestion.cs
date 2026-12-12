namespace Sufler.Core;

public enum SuggestionKind
{
    Completion,
    Correction,
    Grammar
}

// Choosing a suggestion replaces Text[ReplaceStart..] (equal to OldText) with NewText.
public sealed record Suggestion(string Display, string Hint, SuggestionKind Kind, int ReplaceStart, string OldText, string NewText)
{
    public bool EndsWithAutoSpace { get; init; }
}

public sealed record SuggestionOptions(int MaxSuggestions, int MinWordLength, bool AddSpace, char ApostropheStyle);
