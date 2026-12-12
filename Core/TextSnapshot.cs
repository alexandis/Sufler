namespace Sufler.Core;

// Text around the caret within the current paragraph. Caret is the index between Before and After.
public sealed record TextSnapshot(string Before, string After, bool FromUiAutomation, bool ParagraphStartKnown)
{
    private static readonly char[] LineBreaks = ['\n', '\r', '\v', '\f', '\u2028', '\u2029'];

    public string Text { get; } = Before + After;

    public int Caret => Before.Length;

    public static TextSnapshot FromTyping(string typed, bool paragraphStartKnown)
    {
        return new TextSnapshot(typed, string.Empty, false, paragraphStartKnown);
    }

    // reachedStart: the reader got the text up to the very beginning of the field.
    public static TextSnapshot FromField(string before, string after, bool reachedStart)
    {
        var lineBreak = before.LastIndexOfAny(LineBreaks);
        var paragraphBefore = lineBreak >= 0 ? before[(lineBreak + 1)..] : before;
        var lineEnd = after.IndexOfAny(LineBreaks);
        var paragraphAfter = lineEnd >= 0 ? after[..lineEnd] : after;
        return new TextSnapshot(paragraphBefore, paragraphAfter, true, lineBreak >= 0 || reachedStart);
    }
}
