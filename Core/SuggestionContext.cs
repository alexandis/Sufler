namespace Sufler.Core;

public enum ContextKind
{
    None,
    InWord,
    AfterWord
}

// What surrounds the caret: the word it touches (or the word just finished) and the sentence it is in.
public sealed class SuggestionContext
{
    private SuggestionContext()
    {
    }

    public ContextKind Kind { get; private init; }

    public string Text { get; private init; } = string.Empty;

    public int Caret { get; private init; }

    public int WordStart { get; private init; }

    public int WordEnd { get; private init; }

    public string Word => Text[WordStart..WordEnd];

    // Separators between the finished word and the caret (AfterWord only).
    public string Trailing => Kind == ContextKind.AfterWord ? Text[WordEnd..Caret] : string.Empty;

    // Compound words ("well-known") keep their inner hyphens.
    public bool WordHasHyphen => Word.Contains('-');

    public bool WordEndsText => WordEnd == Text.Length;

    // Part of an address, e-mail, path or identifier ("github.com", "user@mail"): not a dictionary word.
    public bool WordIsInToken => IsTokenJoint(WordStart - 1, -1) || IsTokenJoint(WordEnd, 1);

    public int SentenceStart { get; private init; }

    public int SentenceEnd { get; private init; }

    // False when the sentence may have started before the known text did.
    public bool SentenceStartIsKnown { get; private init; }

    public bool ParagraphStartKnown { get; private init; }

    // False when the text may begin in the middle of a word (the caret was moved and the field text is unknown).
    public bool StartsAtWordBoundary { get; private init; }

    // A word touching the start of the known text may really be longer: replacing it would cut it.
    public bool WordStartIsKnown => WordStart > 0 || StartsAtWordBoundary;

    // End of the first word of the text; findings before it are unreliable when the start is not a word boundary.
    public int FirstWordEnd
    {
        get
        {
            var index = 0;
            while (index < Text.Length && !char.IsWhiteSpace(Text[index]))
            {
                index++;
            }
            return index;
        }
    }

    // Words between the sentence start and the caret.
    public int SentenceWordCount { get; private init; }

    public int ParagraphWordCount { get; private init; }

    public string Sentence => Text[SentenceStart..SentenceEnd];

    private bool IsTokenJoint(int position, int direction)
    {
        if (Kind == ContextKind.None || position < 0 || position >= Text.Length || !IsTokenChar(Text[position]))
        {
            return false;
        }
        var beyond = position + direction;
        return beyond >= 0 && beyond < Text.Length && !char.IsWhiteSpace(Text[beyond]);
    }

    private static bool IsTokenChar(char c)
    {
        return c is '.' or '/' or '\\' or '@' or ':' or '_' or '#' or '=' or '&' or '?' or '%';
    }

    public static SuggestionContext Analyze(string typed, bool paragraphStartKnown)
    {
        return Analyze(TextSnapshot.FromTyping(typed, paragraphStartKnown ? BufferOrigin.ParagraphStart : BufferOrigin.FieldEntered));
    }

    public static SuggestionContext Analyze(TextSnapshot snapshot)
    {
        var text = snapshot.Text;
        var caret = snapshot.Caret;
        var kind = ContextKind.InWord;
        var wordEnd = caret;
        while (wordEnd < text.Length && IsWordCharAt(text, wordEnd))
        {
            wordEnd++;
        }
        var wordStart = FindWordStart(text, caret, wordEnd);
        if (wordStart == wordEnd)
        {
            kind = ContextKind.AfterWord;
            wordEnd = caret;
            while (wordEnd > 0 && !TextRules.IsWordChar(text[wordEnd - 1]))
            {
                wordEnd--;
            }
            wordStart = FindWordStart(text, wordEnd, wordEnd);
        }
        while (wordStart < wordEnd && TextRules.IsApostrophe(text[wordStart]))
        {
            wordStart++;
        }
        while (wordEnd > wordStart && wordEnd > caret && TextRules.IsApostrophe(text[wordEnd - 1]))
        {
            wordEnd--;
        }
        if (wordStart == wordEnd)
        {
            kind = ContextKind.None;
            wordStart = caret;
            wordEnd = caret;
        }
        var (sentenceStart, afterTerminator) = FindSentenceStart(text, caret);
        return new SuggestionContext
        {
            Kind = kind,
            Text = text,
            Caret = caret,
            WordStart = wordStart,
            WordEnd = wordEnd,
            SentenceStart = sentenceStart,
            SentenceEnd = FindSentenceEnd(text, caret),
            SentenceStartIsKnown = afterTerminator || snapshot.ParagraphStartKnown,
            ParagraphStartKnown = snapshot.ParagraphStartKnown,
            StartsAtWordBoundary = snapshot.StartsAtWordBoundary,
            SentenceWordCount = CountWords(text, sentenceStart, caret),
            ParagraphWordCount = CountWords(text, 0, text.Length)
        };
    }

    private static int FindWordStart(string text, int position, int wordEnd)
    {
        var start = position;
        while (start > 0 && IsWordContinuation(text, start, wordEnd))
        {
            start--;
        }
        return start;
    }

    // Moving left: a hyphen belongs to the word only between two word characters.
    private static bool IsWordContinuation(string text, int position, int wordEnd)
    {
        var previous = text[position - 1];
        if (TextRules.IsWordChar(previous))
        {
            return true;
        }
        return previous == '-'
            && position >= 2
            && position < wordEnd
            && TextRules.IsWordChar(text[position])
            && TextRules.IsWordChar(text[position - 2]);
    }

    // Moving right: the same rule for a hyphen at the given position.
    private static bool IsWordCharAt(string text, int position)
    {
        var current = text[position];
        if (TextRules.IsWordChar(current))
        {
            return true;
        }
        return current == '-'
            && position > 0
            && position + 1 < text.Length
            && TextRules.IsWordChar(text[position - 1])
            && TextRules.IsWordChar(text[position + 1]);
    }

    private static (int Start, bool AfterTerminator) FindSentenceStart(string text, int caret)
    {
        var end = caret;
        while (end > 0 && char.IsWhiteSpace(text[end - 1]))
        {
            end--;
        }
        if (end < caret && end > 0 && TextRules.IsSentenceTerminator(text[end - 1]))
        {
            // "Hola. |": the caret is already at the start of the next sentence.
            return (SkipWhitespace(text, end), true);
        }
        while (end > 0 && TextRules.IsSentenceTerminator(text[end - 1]))
        {
            end--;
        }
        for (var i = end - 1; i >= 0; i--)
        {
            if (TextRules.IsSentenceTerminator(text[i]) && i + 1 < text.Length && char.IsWhiteSpace(text[i + 1]))
            {
                return (SkipWhitespace(text, i + 1), true);
            }
        }
        return (SkipWhitespace(text, 0), false);
    }

    private static int FindSentenceEnd(string text, int caret)
    {
        for (var i = caret; i < text.Length; i++)
        {
            if (!TextRules.IsSentenceTerminator(text[i]))
            {
                continue;
            }
            var end = i + 1;
            while (end < text.Length && TextRules.IsSentenceTerminator(text[end]))
            {
                end++;
            }
            if (end == text.Length || char.IsWhiteSpace(text[end]))
            {
                return end;
            }
        }
        return text.Length;
    }

    private static int SkipWhitespace(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
        return index;
    }

    private static int CountWords(string text, int start, int end)
    {
        var count = 0;
        var inWord = false;
        for (var i = start; i < end; i++)
        {
            var isLetter = char.IsLetter(text[i]);
            if (isLetter && !inWord)
            {
                count++;
            }
            inWord = isLetter || (inWord && TextRules.IsWordChar(text[i]));
        }
        return count;
    }
}
