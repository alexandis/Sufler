using System.Text;

namespace Sufler.Core;

// Mirror of the text typed right before the caret. Invariant: it is always a suffix
// of the real text before the caret; anything that may break this resets it.
public sealed class TextBuffer
{
    private const int MaxLength = 2000;
    private readonly StringBuilder _text = new();

    public string Text => _text.ToString();

    public int Length => _text.Length;

    public int Version { get; private set; }

    // True when the buffer begins at a known paragraph start (e.g. right after Enter).
    public bool StartsAtParagraph { get; private set; }

    public void Reset(bool paragraphStart)
    {
        _text.Clear();
        StartsAtParagraph = paragraphStart;
        Version++;
    }

    public void Append(string text)
    {
        if (text.Length == 0)
        {
            return;
        }
        _text.Append(text);
        if (_text.Length > MaxLength)
        {
            _text.Remove(0, _text.Length - MaxLength);
            StartsAtParagraph = false;
        }
        Version++;
    }

    public void Backspace()
    {
        if (_text.Length == 0)
        {
            StartsAtParagraph = false;
            Version++;
            return;
        }
        var start = TextElements.LastElementStart(_text.ToString());
        _text.Remove(start, _text.Length - start);
        Version++;
    }

    // Used after an edit made by this program: the text before the caret is known again.
    public void Replace(string textBeforeCaret, bool paragraphStart)
    {
        _text.Clear();
        _text.Append(textBeforeCaret.Length > MaxLength ? textBeforeCaret[^MaxLength..] : textBeforeCaret);
        StartsAtParagraph = paragraphStart && textBeforeCaret.Length <= MaxLength;
        Version++;
    }
}
