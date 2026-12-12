namespace Sufler.Core;

public enum TypingOutcome
{
    // The text was added to the mirror.
    Appended,

    // The result in the field is not predictable; the mirror was reset.
    Reset,

    // The key must be swallowed and Replacement typed after one Backspace: "word |" + "," becomes "word, |".
    MoveAutoSpace
}

public readonly record struct TypingResult(TypingOutcome Outcome, string Replacement);

// Keeps the mirror of the text typed before the caret in step with what the focused field shows:
// dead keys, the automatic space after an accepted word, edits made by this program.
public sealed class TypingTracker
{
    private readonly TextBuffer _buffer = new();
    private char? _pendingDeadKey;
    private bool _autoSpacePending;

    public int Version => _buffer.Version;

    public string Text => _buffer.Text;

    public bool IsEmpty => _buffer.Length == 0 && _pendingDeadKey == null;

    public TextSnapshot Snapshot()
    {
        return TextSnapshot.FromTyping(_buffer.Text, _buffer.Origin);
    }

    public void Reset(BufferOrigin origin)
    {
        _buffer.Reset(origin);
        _pendingDeadKey = null;
        _autoSpacePending = false;
    }

    public void Backspace()
    {
        _pendingDeadKey = null;
        _autoSpacePending = false;
        _buffer.Backspace();
    }

    // Returns false when two dead keys in a row made the result unpredictable (the mirror is reset then).
    public bool DeadKey(char deadChar)
    {
        if (_pendingDeadKey != null)
        {
            Reset(BufferOrigin.CaretMoved);
            return false;
        }
        _pendingDeadKey = deadChar;
        return true;
    }

    public TypingResult Type(string text)
    {
        if (_pendingDeadKey is char deadKey)
        {
            _pendingDeadKey = null;
            var composed = DeadKeyComposer.Compose(deadKey, text);
            if (composed == null)
            {
                Reset(BufferOrigin.CaretMoved);
                return new TypingResult(TypingOutcome.Reset, string.Empty);
            }
            text = composed;
        }
        if (_autoSpacePending && TextRules.IsClosingPunctuation(text) && _buffer.Text.EndsWith(' '))
        {
            _autoSpacePending = false;
            var replacement = text + " ";
            _buffer.Backspace();
            _buffer.Append(replacement);
            return new TypingResult(TypingOutcome.MoveAutoSpace, replacement);
        }
        _autoSpacePending = false;
        _buffer.Append(text);
        return new TypingResult(TypingOutcome.Appended, string.Empty);
    }

    // After this program changed the field: the text before the caret is known again.
    public void Applied(string textBeforeCaret, BufferOrigin origin, bool autoSpace)
    {
        _buffer.Replace(textBeforeCaret, origin);
        _pendingDeadKey = null;
        _autoSpacePending = autoSpace;
    }
}
