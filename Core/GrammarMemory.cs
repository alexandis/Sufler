using System;
using System.Collections.Generic;

namespace Sufler.Core;

// Remembers grammar findings already shown or dismissed in this session, so the same
// finding does not pop up after every pause while the user keeps typing.
public sealed class GrammarMemory
{
    private const int Capacity = 5000;
    private readonly HashSet<string> _shown = new(StringComparer.Ordinal);
    private readonly HashSet<string> _dismissed = new(StringComparer.Ordinal);

    public bool WasShown(string key)
    {
        return _shown.Contains(key);
    }

    public bool IsDismissed(string key)
    {
        return _dismissed.Contains(key);
    }

    public void MarkShown(IEnumerable<string> keys)
    {
        Add(_shown, keys);
    }

    public void Dismiss(IEnumerable<string> keys)
    {
        Add(_dismissed, keys);
    }

    private static void Add(HashSet<string> set, IEnumerable<string> keys)
    {
        if (set.Count > Capacity)
        {
            set.Clear();
        }
        set.UnionWith(keys);
    }
}
