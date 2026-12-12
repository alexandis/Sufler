using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Sufler.Core;

namespace Sufler.Downloads;

internal static class DictionaryInstaller
{
    public static async Task InstallAsync
    (
        Downloader downloader,
        DictionaryStore store,
        LanguageInfo language,
        IProgress<DownloadStatus>? progress,
        CancellationToken token
    )
    {
        var name = language.DisplayName;
        var code = language.Code;
        await downloader.DownloadAsync(language.AffixUrl, store.AffixPath(code), $"{name}: правила (.aff)", progress, token);
        await downloader.DownloadAsync(language.DictionaryUrl, store.DictionaryPath(code), $"{name}: словник (.dic)", progress, token);
        try
        {
            await downloader.DownloadAsync(language.FrequencyUrl, store.FrequencyPath(code), $"{name}: частотний список", progress, token);
        }
        catch (HttpRequestException ex)
        {
            // Completions still work from dictionary root words without frequencies.
            Log.Warn($"Frequency list for '{language.Code}' unavailable: {ex.Message}");
        }
    }
}
