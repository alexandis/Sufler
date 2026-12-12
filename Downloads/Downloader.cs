using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Sufler.Downloads;

internal readonly record struct DownloadStatus(string Title, long Received, long? Total);

internal sealed class Downloader : IDisposable
{
    private const int ReportIntervalMs = 150;
    private readonly HttpClient _http;

    public Downloader()
    {
        _http = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Sufler/1.0");
    }

    // Downloads to "<destination>.part" first, so an interrupted download never looks complete.
    public async Task DownloadAsync
    (
        string url,
        string destination,
        string title,
        IProgress<DownloadStatus>? progress,
        CancellationToken token
    )
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + ".part";
        using (var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength;
            await using var source = await response.Content.ReadAsStreamAsync(token);
            await using var target = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            var buffer = new byte[81920];
            long received = 0;
            long lastReport = 0;
            int read;
            progress?.Report(new DownloadStatus(title, 0, total));
            while ((read = await source.ReadAsync(buffer, token)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), token);
                received += read;
                if (Environment.TickCount64 - lastReport > ReportIntervalMs)
                {
                    lastReport = Environment.TickCount64;
                    progress?.Report(new DownloadStatus(title, received, total));
                }
            }
            progress?.Report(new DownloadStatus(title, received, total));
        }
        File.Move(temporary, destination, overwrite: true);
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
