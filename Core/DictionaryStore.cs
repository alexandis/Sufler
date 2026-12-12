using System.IO;

namespace Sufler.Core;

public sealed class DictionaryStore
{
    public DictionaryStore(string root)
    {
        Root = root;
    }

    public string Root { get; }

    public string LanguageDir(string language)
    {
        return Path.Combine(Root, language);
    }

    public string AffixPath(string language)
    {
        return Path.Combine(LanguageDir(language), language + ".aff");
    }

    public string DictionaryPath(string language)
    {
        return Path.Combine(LanguageDir(language), language + ".dic");
    }

    public string FrequencyPath(string language)
    {
        return Path.Combine(LanguageDir(language), language + ".freq.txt");
    }

    public bool IsInstalled(string language)
    {
        return File.Exists(AffixPath(language)) && File.Exists(DictionaryPath(language));
    }
}
