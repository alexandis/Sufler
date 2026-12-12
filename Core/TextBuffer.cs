using System.Text;

namespace Sufler.Core;

// What is known about the text in front of the buffer.
public enum BufferOrigin
{
    // Right after Enter: the buffer starts a new paragraph.
    ParagraphStart,

    // Focus moved to another field: the buffer is assumed to start at a word boundary.
    FieldEntered,

    // The caret was moved inside existing text (mouse, arrows, deleting past the start):
    // the buffer may start in the middle of a word.
    CaretMoved
}

// Mirror of the text typed right before the caret. Invariant: it is always a suffix
// of the real text before the caret; anything that may break this resets it.
public sealed class TextBuffer
{
    private const int MaxLength = 2000;
    private readonly StringBuilder _text = new();

    public string Text => _text.ToString();

    public int Length => _text.Length;

    public int Version { get; private set; }

    public BufferOrigin Origin { get; private set; } = BufferOrigin.FieldEntered;

    public void Reset(BufferOrigin origin)
    {
        _text.Clear();
        Origin = origin;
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
            Origin = BufferOrigin.CaretMoved;
        }
        Version++;
    }

    public void Backspace()
    {
        if (_text.Length == 0)
        {
            // Deleting text the buffer never saw.
            Origin = BufferOrigin.CaretMoved;
            Version++;
            return;
        }
        var start = TextElements.LastElementStart(_text.ToString());
        _text.Remove(start, _text.Length - start);
        Version++;
    }

    // Used after an edit made by this program: the text before the caret is known again.
    public void Replace(string textBeforeCaret, BufferOrigin origin)
    {
        _text.Clear();
        if (textBeforeCaret.Length > MaxLength)
        {
            _text.Append(textBeforeCaret[^MaxLength..]);
            Origin = BufferOrigin.CaretMoved;
        }
        else
        {
            _text.Append(textBeforeCaret);
            Origin = origin;
        }
        Version++;
    }
}
