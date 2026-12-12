using System;
using System.Collections.Generic;
using System.Linq;

namespace Sufler.Core;

// Chooses the text to work with and turns a chosen suggestion into keystrokes.
public static class SuggestionApplier
{
    // The field's own text wins, unless it contradicts what was just typed (the field may lag behind).
    public static TextSnapshot? ChooseSnapshot(TextSnapshot? typed, TextSnapshot? field)
    {
        if (field == null)
        {
            return typed;
        }
        if (typed == null || typed.Before.Length == 0 || Agrees(field.Before, typed.Before))
        {
            return field;
        }
        return typed;
    }

    public static bool Agrees(string fieldBefore, string typed)
    {
        return fieldBefore.EndsWith(typed, StringComparison.Ordinal) || typed.EndsWith(fieldBefore, StringComparison.Ordinal);
    }

    // The text read again right before typing must match the text the suggestion was made for.
    public static bool IsUnchanged(TextSnapshot shown, TextSnapshot? current)
    {
        return current != null
            && string.Equals(current.Before, shown.Before, StringComparison.Ordinal)
            && string.Equals(current.After, shown.After, StringComparison.Ordinal);
    }

    public static CaretEdit Prepare(TextSnapshot snapshot, Suggestion suggestion, out string textBeforeCaret)
    {
        var edit = CaretEdit.Create
        (
            snapshot.Text,
            snapshot.Caret,
            suggestion.Start,
            suggestion.End,
            suggestion.NewText,
            suggestion.CaretToEnd,
            out var newText,
            out var newCaret,
            suggestion.CaretAfter
        );
        textBeforeCaret = newText[..newCaret];
        return edit;
    }

    // The keyboard layout decides the language, unless the text is written in another script
    // (e.g. a Spanish word clicked while the Ukrainian layout is active).
    public static string? ResolveLanguage(string? layoutLanguage, IReadOnlyList<string> configured, SuggestionContext context)
    {
        var script = TextRules.DetectScript(context.Kind == ContextKind.None ? context.Text : context.Word);
        if (script == Script.Unknown || LanguageCatalog.Find(layoutLanguage ?? string.Empty)?.Script == script)
        {
            return layoutLanguage;
        }
        return configured.FirstOrDefault(code => LanguageCatalog.Find(code)?.Script == script) ?? layoutLanguage;
    }
}
