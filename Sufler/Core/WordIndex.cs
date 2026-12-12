using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Sufler.Core;

// Key is the skeleton (lower case, no diacritics, apostrophes or hyphens).
// Verified means the spell checker has already accepted Word.
public readonly record struct IndexedWord(string Word, string Key, long Count, bool Verified);

// Words sorted by skeleton: prefix lookup ignores case, diacritics, apostrophes and hyphens.
public sealed class WordIndex
{
    private readonly IndexedWord[] _entries;
    private readonly Dictionary<string, long> _counts;

    private WordIndex(IndexedWord[] entries, Dictionary<string, long> counts)
    {
        _entries = entries;
        _counts = counts;
    }

    public int Count => _entries.Length;

    // accept returns the spelling to keep (possibly capitalized) or null to drop a frequency-list word.
    public static WordIndex Build
    (
        IReadOnlyList<(string Word, long Count)> frequency,
        IEnumerable<string> extraWords,
        Func<string, string?>? accept
    )
    {
        var tokenCounts = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (word, count) in frequency)
        {
            var key = TextRules.NormalizeApostrophes(word).ToLowerInvariant();
            tokenCounts[key] = Math.Max(count, tokenCounts.GetValueOrDefault(key));
        }
        var unique = new Dictionary<string, (long Count, bool Verified)>(StringComparer.Ordinal);
        foreach (var (rawWord, count) in frequency)
        {
            var word = Normalize(rawWord);
            if (!TextRules.IsDictionaryWord(word))
            {
                continue;
            }
            var accepted = accept == null ? word : accept(word);
            if (accepted == null)
            {
                continue;
            }
            if (!unique.TryGetValue(accepted, out var existing) || count > existing.Count)
            {
                unique[accepted] = (count, accept != null);
            }
        }
        foreach (var rawWord in extraWords)
        {
            var word = Normalize(rawWord);
            if (!TextRules.IsDictionaryWord(word) || unique.ContainsKey(word))
            {
                continue;
            }
            unique[word] = (EstimateCount(word, tokenCounts), false);
        }
        var entries = new IndexedWord[unique.Count];
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        var index = 0;
        foreach (var (word, data) in unique)
        {
            var key = TextRules.Skeleton(word);
            entries[index++] = new IndexedWord(word, key == word ? word : key, data.Count, data.Verified);
            if (data.Count > 0)
            {
                var lower = word.ToLowerInvariant();
                counts[lower] = Math.Max(data.Count, counts.GetValueOrDefault(lower));
            }
        }
        Array.Sort(entries, (first, second) => string.CompareOrdinal(first.Key, second.Key));
        return new WordIndex(entries, counts);
    }

    // Format: "word count" per line (FrequencyWords lists).
    public static List<(string Word, long Count)> ReadFrequencyFile(string path)
    {
        var result = new List<(string Word, long Count)>();
        foreach (var line in File.ReadLines(path, Encoding.UTF8))
        {
            var separator = line.LastIndexOf(' ');
            if (separator <= 0)
            {
                continue;
            }
            if (long.TryParse(line.AsSpan(separator + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
            {
                result.Add((line[..separator].Trim(), count));
            }
        }
        return result;
    }

    public long GetCount(string word)
    {
        return _counts.GetValueOrDefault(TextRules.NormalizeApostrophes(word).ToLowerInvariant());
    }

    // The most frequent words whose key starts with the prefix; ties prefer shorter words.
    public List<IndexedWord> FindByPrefix(string keyPrefix, int limit)
    {
        var queue = new PriorityQueue<IndexedWord, (long Count, int NegativeLength)>();
        for (var i = LowerBound(keyPrefix); i < _entries.Length; i++)
        {
            var entry = _entries[i];
            if (!entry.Key.StartsWith(keyPrefix, StringComparison.Ordinal))
            {
                break;
            }
            queue.Enqueue(entry, (entry.Count, -entry.Word.Length));
            if (queue.Count > limit)
            {
                queue.Dequeue();
            }
        }
        var result = new List<IndexedWord>(queue.Count);
        while (queue.Count > 0)
        {
            result.Add(queue.Dequeue());
        }
        result.Reverse();
        return result;
    }

    private static string Normalize(string word)
    {
        return TextRules.NormalizeApostrophes(word.Normalize(NormalizationForm.FormC));
    }

    // Subtitle-based lists split words at apostrophes ("don't" -> "don" + "t"),
    // so such words get the count of their rarest part as an estimate.
    private static long EstimateCount(string word, Dictionary<string, long> tokenCounts)
    {
        if (word.IndexOf(TextRules.AsciiApostrophe) < 0)
        {
            return 0;
        }
        long estimate = long.MaxValue;
        foreach (var part in word.ToLowerInvariant().Split(TextRules.AsciiApostrophe, StringSplitOptions.RemoveEmptyEntries))
        {
            estimate = Math.Min(estimate, tokenCounts.GetValueOrDefault(part));
        }
        return estimate == long.MaxValue ? 0 : estimate;
    }

    private int LowerBound(string key)
    {
        var low = 0;
        var high = _entries.Length;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            if (string.CompareOrdinal(_entries[middle].Key, key) < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        return low;
    }
}
