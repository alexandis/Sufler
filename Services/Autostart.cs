using System;
using System.IO;
using System.Security;
using Microsoft.Win32;
using Sufler.Core;

namespace Sufler.Services;

// Per-user autostart via HKCU\...\Run (no administrator rights needed).
internal static class Autostart
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Sufler";

    public static void Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
            if (!enabled)
            {
                key.DeleteValue(ValueName, false);
                return;
            }
            var path = Environment.ProcessPath;
            if (path != null)
            {
                key.SetValue(ValueName, $"\"{path}\"");
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            Log.Error("Autostart update failed", ex);
        }
    }
}
