using System;
using System.IO;

namespace Sufler.Core;

// Diagnostic log. Typed text must never be written here.
public static class Log
{
    private const long MaxSize = 1024 * 1024;
    private static readonly object Sync = new();
    private static string? _path;

    public static void Initialize(string path)
    {
        _path = path;
        try
        {
            var info = new FileInfo(path);
            if (info.Exists && info.Length > MaxSize)
            {
                File.Move(path, path + ".old", overwrite: true);
            }
        }
        catch (IOException)
        {
        }
    }

    public static void Info(string message)
    {
        Write("INFO", message);
    }

    public static void Warn(string message)
    {
        Write("WARN", message);
    }

    public static void Error(string message, Exception? exception = null)
    {
        Write("ERROR", exception == null ? message : $"{message}: {exception}");
    }

    private static void Write(string level, string message)
    {
        if (_path == null)
        {
            return;
        }
        lock (Sync)
        {
            try
            {
                File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
