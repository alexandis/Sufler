using System.Collections.Generic;
using System.Text;

namespace Sufler.Core;

// Reproduces what Windows outputs for "dead key + next key" (e.g. ´ + a = á).
public static class DeadKeyComposer
{
    private static readonly Dictionary<char, char> CombiningMarks = new()
    {
        ['\u00B4'] = '\u0301',
        ['\''] = '\u0301',
        ['`'] = '\u0300',
        ['^'] = '\u0302',
        ['\u02C6'] = '\u0302',
        ['~'] = '\u0303',
        ['\u02DC'] = '\u0303',
        ['\u00A8'] = '\u0308',
        ['"'] = '\u0308',
        ['\u00B8'] = '\u0327',
        ['\u02C7'] = '\u030C',
        ['\u02D8'] = '\u0306',
        ['\u00B0'] = '\u030A',
        ['\u02DA'] = '\u030A',
        ['\u02DD'] = '\u030B',
        ['\u02DB'] = '\u0328',
        ['\u02D9'] = '\u0307',
        ['\u00AF'] = '\u0304'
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
