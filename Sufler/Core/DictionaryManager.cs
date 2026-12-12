using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Sufler.Core;

// Loads dictionaries in the background; callers never wait for a load.
public sealed class DictionaryManager
{
    private readonly DictionaryStore _store;
    private readonly ConcurrentDictionary<string, Lazy<Task<LanguageDictionary?>>> _loads = new(StringComparer.Ordinal);

    public DictionaryManager(DictionaryStore store)
    {
        _store = store;
    }

    public DictionaryStore Store => _store;

    public LanguageDictionary? TryGet(string language)
    {
        var task = GetLoadTask(language);
        return task.IsCompletedSuccessfully ? task.Result : null;
    }

    public void Preload(IEnumerable<string> languages)
    {
        foreach (var language in languages)
        {
            GetLoadTask(language);
        }
    }

    public void Invalidate(string language)
    {
        _loads.TryRemove(language, out _);
    }

    private Task<LanguageDictionary?> GetLoadTask(string language)
    {
        var lazy = _loads.GetOrAdd(language, code => new Lazy<Task<LanguageDictionary?>>(() => Task.Run(() => Load(code))));
        return lazy.Value;
    }

    private LanguageDictionary? Load(string language)
    {
        if (!_store.IsInstalled(language))
        {
            return null;
        }
        try
        {
            var stopwatch = Stopwatch.StartNew();
            var dictionary = LanguageDictionary.Load
            (
                language,
                _store.AffixPath(language),
                _store.DictionaryPath(language),
                _store.FrequencyPath(language)
            );
            Log.Info($"Dictionary '{language}' loaded in {stopwatch.ElapsedMilliseconds} ms, {dictionary.IndexedWordCount} indexed words");
            return dictionary;
        }
        catch (Exception ex)
        {
            Log.Error($"Failed to load dictionary '{language}'", ex);
            return null;
        }
    }
}
