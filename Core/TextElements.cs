using System.Collections.Generic;
using System.Globalization;

namespace Sufler.Core;

// Text elements (grapheme clusters) are what a single Backspace removes in most editors.
public static class TextElements
{
    public static List<string> Split(string text)
    {
        var elements = new List<string>();
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            elements.Add(enumerator.GetTextElement());
        }
        return elements;
    }

    public static int Count(string text)
    {
        return new StringInfo(text).LengthInTextElements;
    }

    public static int LastElementStart(string text)
    {
        var start = 0;
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            start = enumerator.ElementIndex;
        }
        return start;
    }
}
