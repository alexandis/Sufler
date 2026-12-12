using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Sufler.Core;
using Sufler.Downloads;

namespace Sufler.Grammar;

// Portable Java runtime (Eclipse Temurin 21) + LanguageTool server, both unpacked into the app data folder.
internal static class LanguageToolInstaller
{
    private const string LanguageToolUrl = "https://languagetool.org/download/LanguageTool-stable.zip";
    private const string JavaUrlTemplate = "https://api.adoptium.net/v3/binary/latest/21/ga/windows/{0}/jre/hotspot/normal/eclipse";

    public static bool IsInstalled => FindJava() != null && FindServerJar() != null;

    public static string? FindJava()
    {
        return FindFile(AppPaths.JavaDir, "java.exe");
    }

    public static string? FindServerJar()
    {
        return FindFile(AppPaths.LanguageToolDir, "languagetool-server.jar");
    }

    public static async Task InstallAsync(Downloader downloader, IProgress<DownloadStatus>? progress, CancellationToken token)
    {
        if (FindJava() == null)
        {
            var architecture = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "aarch64" : "x64";
            var javaUrl = string.Format(CultureInfo.InvariantCulture, JavaUrlTemplate, architecture);
            await DownloadAndExtractAsync
            (
                downloader,
                javaUrl,
                "jre.zip",
                AppPaths.JavaDir,
                "Java Runtime (Temurin 21)",
                progress,
                token
            );
        }
        if (FindServerJar() == null)
        {
            await DownloadAndExtractAsync
            (
                downloader,
                LanguageToolUrl,
                "languagetool.zip",
                AppPaths.LanguageToolDir,
                "LanguageTool",
                progress,
                token
            );
        }
    }

    private static async Task DownloadAndExtractAsync
    (
        Downloader downloader,
        string url,
        string fileName,
        string targetDir,
        string title,
        IProgress<DownloadStatus>? progress,
        CancellationToken token
    )
    {
        var archive = Path.Combine(AppPaths.DownloadsDir, fileName);
        await downloader.DownloadAsync(url, archive, title, progress, token);
        progress?.Report(new DownloadStatus($"{title}: розпакування…", 0, null));
        await Task.Run
        (
            () =>
            {
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, recursive: true);
                }
                ZipFile.ExtractToDirectory(archive, targetDir, overwriteFiles: true);
            },
            token
        );
        File.Delete(archive);
    }

    private static string? FindFile(string root, string fileName)
    {
        if (!Directory.Exists(root))
        {
            return null;
        }
        return Directory.EnumerateFiles(root, fileName, SearchOption.AllDirectories).FirstOrDefault();
    }
}
