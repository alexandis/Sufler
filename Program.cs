using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Sufler.Core;
using Sufler.Input;

namespace Sufler;

internal static class Program
{
    // The installer uses these names to find a running instance and ask it to exit.
    public const string SingleInstanceMutexName = @"Local\Sufler.SingleInstance";
    public const string ExitEventName = @"Local\Sufler.Exit";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            return;
        }
        // Some Hunspell dictionaries declare legacy code pages (KOI8-R, ISO-8859-x).
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Directory.CreateDirectory(AppPaths.DataRoot);
        Log.Initialize(AppPaths.LogFile);
        Log.Info($"Sufler {typeof(Program).Assembly.GetName().Version} starting");
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Error("Unhandled UI exception", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("Unhandled exception", e.ExceptionObject as Exception);
        ApplicationConfiguration.Initialize();
        var firstRun = !File.Exists(AppPaths.SettingsFile);
        var settings = AppSettings.Load(AppPaths.SettingsFile);
        if (firstRun)
        {
            settings.Languages = KeyboardLayouts.InstalledLanguages()
                .Where(code => LanguageCatalog.Find(code) != null)
                .ToList();
            if (settings.Languages.Count == 0)
            {
                settings.Languages.Add("en");
            }
            settings.Save(AppPaths.SettingsFile);
        }
        Application.Run(new TrayApplicationContext(settings, firstRun));
    }
}
