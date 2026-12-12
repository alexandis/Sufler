using System;
using System.Globalization;
using System.Text;

namespace Sufler.Core;

public enum CasePattern
{
    Lower,
    Capitalized,
    Upper,
    Mixed
}

public static class TextRules
{
    public const char AsciiApostrophe = '\'';

    public static bool IsApostrophe(char c)
    {
        return c == '\'' || c == '’' || c == 'ʼ';
    }

    public static bool IsWordChar(char c)
    {
        if (char.IsLetterOrDigit(c) || IsApostrophe(c))
        {
            return true;
        }
        return IsCombiningMark(c);
    }

    public static bool IsCombiningMark(char c)
    {
        var category = char.GetUnicodeCategory(c);
        return category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
    }

    public static bool IsSentenceTerminator(char c)
    {
        return c is '.' or '!' or '?' or '…';
    }

    public static bool IsClosingPunctuation(string text)
    {
        return text is "." or "," or "!" or "?" or ";" or ":" or ")" or "…";
    }

    public static bool IsDictionaryWord(string word)
    {
        if (word.Length == 0 || !char.IsLetter(word[0]))
        {
            return false;
        }
        foreach (var c in word)
        {
            if (!char.IsLetter(c) && !IsCombiningMark(c) && !IsApostrophe(c) && c != '-')
            {
                return false;
            }
        }
        var last = word[^1];
        return last != '-' && !IsApostrophe(last);
    }

    public static string NormalizeApostrophes(string text)
    {
        if (text.IndexOfAny(['’', 'ʼ']) < 0)
        {
            return text;
        }
        return text.Replace('’', AsciiApostrophe).Replace('ʼ', AsciiApostrophe);
    }

    public static char? FindApostrophe(string text)
    {
        foreach (var c in text)
        {
            if (IsApostrophe(c))
            {
                return c;
            }
        }
        return null;
    }

    public static string ApplyApostropheStyle(string text, char style)
    {
        if (style == AsciiApostrophe || text.IndexOf(AsciiApostrophe) < 0)
        {
            return text;
        }
        return text.Replace(AsciiApostrophe, style);
    }

    // Lower-cased form without diacritics, used for accent-insensitive prefix search.
    public static string Fold(string text)
    {
        var decomposed = NormalizeApostrophes(text).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (!IsCombiningMark(c))
            {
                builder.Append(c);
            }
        }
        return builder.ToString();
    }

    // Folded form without apostrophes and hyphens, used to compare spelling similarity.
    public static string Skeleton(string text)
    {
        var folded = Fold(text);
        var builder = new StringBuilder(folded.Length);
        foreach (var c in folded)
        {
            if (c != AsciiApostrophe && c != '-')
            {
                builder.Append(c);
            }
        }
        return builder.ToString();
    }

    public static int CommonPrefixLength(string first, string second)
    {
        var length = 0;
        while (length < first.Length && length < second.Length && first[length] == second[length])
        {
            length++;
        }
        return length;
    }

    public static CasePattern DetectCase(string word)
    {
        var letters = 0;
        var upper = 0;
        var firstUpper = false;
        foreach (var c in word)
        {
            if (!char.IsLetter(c))
            {
                continue;
            }
            if (letters == 0)
            {
                firstUpper = char.IsUpper(c);
            }
            letters++;
            if (char.IsUpper(c))
            {
                upper++;
            }
        }
        if (upper == 0)
        {
            return CasePattern.Lower;
        }
        if (upper == letters && letters > 1)
        {
            return CasePattern.Upper;
        }
        if (firstUpper && upper == 1)
        {
            return CasePattern.Capitalized;
        }
        return CasePattern.Mixed;
    }

    public static string ApplyCase(string word, CasePattern pattern, CultureInfo culture)
    {
        return pattern switch
        {
            CasePattern.Upper => word.ToUpper(culture),
            CasePattern.Capitalized => Capitalize(word, culture),
            _ => word
        };
    }

    public static string Capitalize(string word, CultureInfo culture)
    {
        for (var i = 0; i < word.Length; i++)
        {
            if (char.IsLetter(word[i]))
            {
                if (char.IsUpper(word[i]))
                {
                    return word;
                }
                return string.Concat(word.AsSpan(0, i), char.ToUpper(word[i], culture).ToString(), word.AsSpan(i + 1));
            }
        }
        return word;
    }
}
