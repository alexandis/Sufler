using System.Collections.Generic;
using System.Text;

namespace Sufler.Core;

// Reproduces what Windows outputs for "dead key + next key" (e.g. ´ + a = á).
public static class DeadKeyComposer
{
    private static readonly Dictionary<char, char> CombiningMarks = new()
    {
        ['´'] = '́',
        ['\''] = '́',
        ['`'] = '̀',
        ['^'] = '̂',
        ['ˆ'] = '̂',
        ['~'] = '̃',
        ['˜'] = '̃',
        ['¨'] = '̈',
        ['"'] = '̈',
        ['¸'] = '̧',
        ['ˇ'] = '̌',
        ['˘'] = '̆',
        ['°'] = '̊',
        ['˚'] = '̊',
        ['˝'] = '̋',
        ['˛'] = '̨',
        ['˙'] = '̇',
        ['¯'] = '̄'
    };

    // Returns null when the result is not predictable; the caller must reset its buffer then.
    public static string? Compose(char deadChar, string next)
    {
        if (next == " ")
        {
            return deadChar.ToString();
        }
        if (next.Length == 1 && CombiningMarks.TryGetValue(deadChar, out var mark))
        {
            var composed = string.Concat(next, mark.ToString()).Normalize(NormalizationForm.FormC);
            if (composed.Length == 1)
            {
                return composed;
            }
        }
        return null;
    }
}
