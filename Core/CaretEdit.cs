using System;
using System.Collections.Generic;
using System.Linq;

namespace Sufler.Core;

// Keystrokes that replace a range of text near the caret: move the caret to the end of the changed part
// (negative = Left, positive = Right), delete it with Backspace, type the new part, move the caret back.
// Counts are in text elements, which is what one arrow press or Backspace handles in most editors.
public readonly record struct CaretEdit(int MoveBefore, int Backspaces, string Insert, int MoveAfter)
{
    public bool IsEmpty => MoveBefore == 0 && Backspaces == 0 && Insert.Length == 0 && MoveAfter == 0;

    public static CaretEdit Create
    (
        string text,
        int caret,
        int start,
        int end,
        string replacement,
        bool caretToEnd,
        out string newText,
        out int newCaret,
        int? explicitCaret = null
    )
    {
        var oldElements = TextElements.Split(text[start..end]);
        var newElements = TextElements.Split(replacement);
        var prefix = 0;
        while (prefix < oldElements.Count && prefix < newElements.Count && oldElements[prefix] == newElements[prefix])
        {
            prefix++;
        }
        var suffix = 0;
        while (suffix < oldElements.Count - prefix
            && suffix < newElements.Count - prefix
            && oldElements[oldElements.Count - 1 - suffix] == newElements[newElements.Count - 1 - suffix])
        {
            suffix++;
        }
        var editStart = start + Length(oldElements.Take(prefix));
        var editEnd = end - Length(oldElements.Skip(oldElements.Count - suffix));
        var insert = string.Concat(newElements.Skip(prefix).Take(newElements.Count - prefix - suffix));
        newText = string.Concat(text.AsSpan(0, editStart), insert, text.AsSpan(editEnd));
        var delta = insert.Length - (editEnd - editStart);
        if (explicitCaret is int target)
        {
            newCaret = target;
        }
        else if (caretToEnd)
        {
            newCaret = start + replacement.Length;
        }
        else if (caret <= editStart)
        {
            newCaret = caret;
        }
        else if (caret >= editEnd)
        {
            newCaret = caret + delta;
        }
        else
        {
            newCaret = editStart + insert.Length;
        }
        var moveBefore = Distance(text, caret, editEnd);
        var moveAfter = Distance(newText, editStart + insert.Length, newCaret);
        return new CaretEdit(moveBefore, TextElements.Count(text[editStart..editEnd]), insert, moveAfter);
    }

    private static int Length(IEnumerable<string> elements)
    {
        return elements.Sum(element => element.Length);
    }

    private static int Distance(string text, int from, int to)
    {
        return from <= to ? TextElements.Count(text[from..to]) : -TextElements.Count(text[to..from]);
    }
}
