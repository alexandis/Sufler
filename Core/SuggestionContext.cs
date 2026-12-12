namespace Sufler.Core;

public enum ContextKind
{
    None,
    InWord,
    AfterWord
}

// What is right before the caret: the current (or just finished) word and the current sentence.
public sealed class SuggestionContext
{
    private SuggestionContext()
    {
    }

    public ContextKind Kind { get; private init; }

    public string Text { get; private init; } = string.Empty;

    public int WordStart { get; private init; }

    public string Word { get; private init; } = string.Empty;

    // Separators typed after the word (empty while the caret is still inside the word).
    public string Trailing { get; private init; } = string.Empty;

    // Compound words ("well-known") keep their inner hyphens.
    public bool WordHasHyphen => Word.Contains('-');

    public int SentenceStart { get; private init; }

    // False when the sentence may have started before the buffer did.
    public bool SentenceStartIsKnown { get; private init; }

    public int SentenceWordCount { get; private init; }

    public string Sentence => Text[SentenceStart..];

    public static SuggestionContext Analyze(string text, bool bufferStartsAtParagraph)
    {
        var wordEnd = text.Length;
        while (wordEnd > 0 && !TextRules.IsWordChar(text[wordEnd - 1]))
        {
            wordEnd--;
        }
        var wordStart = wordEnd;
        while (wordStart > 0 && IsWordContinuation(text, wordStart, wordEnd))
        {
            wordStart--;
        }
        while (wordStart < wordEnd && TextRules.IsApostrophe(text[wordStart]))
        {
            wordStart++;
        }
        if (wordStart == wordEnd)
        {
            return new SuggestionContext { Text = text };
        }
        var (sentenceStart, afterTerminator) = FindSentenceStart(text);
        return new SuggestionContext
        {
            Kind = wordEnd == text.Length ? ContextKind.InWord : ContextKind.AfterWord,
            Text = text,
            WordStart = wordStart,
            Word = text[wordStart..wordEnd],
            Trailing = text[wordEnd..],
            SentenceStart = sentenceStart,
            SentenceStartIsKnown = afterTerminator || bufferStartsAtParagraph,
            SentenceWordCount = CountWords(text, sentenceStart)
        };
    }

    // A hyphen belongs to the word only between two word characters.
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

    private static (int Start, bool AfterTerminator) FindSentenceStart(string text)
    {
        var end = text.Length;
        while (end > 0 && (char.IsWhiteSpace(text[end - 1]) || TextRules.IsSentenceTerminator(text[end - 1])))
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

    private static int SkipWhitespace(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
        return index;
    }

    private static int CountWords(string text, int start)
    {
        var count = 0;
        var inWord = false;
        for (var i = start; i < text.Length; i++)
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
