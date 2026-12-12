using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Sufler.Core;
using Sufler.Native;

namespace Sufler.Input;

internal static class KeyboardLayouts
{
    public static string LayoutId(IntPtr layout)
    {
        return ((ulong)layout.ToInt64() & 0xFFFFFFFF).ToString("X8", CultureInfo.InvariantCulture);
    }

    public static int LanguageId(IntPtr layout)
    {
        return (int)(layout.ToInt64() & 0xFFFF);
    }

    public static string? ResolveLanguage(IntPtr layout, AppSettings settings)
    {
        if (layout == IntPtr.Zero)
        {
            return null;
        }
        var overrides = settings.LayoutLanguageOverrides;
        if (overrides.TryGetValue(LayoutId(layout), out var byLayout))
        {
            return byLayout;
        }
        if (overrides.TryGetValue(LanguageId(layout).ToString("X4", CultureInfo.InvariantCulture), out var byLanguage))
        {
            return byLanguage;
        }
        return LanguageCode(LanguageId(layout));
    }

    public static List<string> InstalledLanguages()
    {
        var count = NativeMethods.GetKeyboardLayoutList(0, null);
        if (count <= 0)
        {
            return [];
        }
        var layouts = new IntPtr[count];
        count = NativeMethods.GetKeyboardLayoutList(count, layouts);
        return layouts
            .Take(count)
            .Select(layout => LanguageCode(LanguageId(layout)))
            .OfType<string>()
            .Distinct()
            .ToList();
    }

    private static string? LanguageCode(int languageId)
    {
        try
        {
            return CultureInfo.GetCultureInfo(languageId).TwoLetterISOLanguageName;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
