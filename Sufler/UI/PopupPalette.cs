using System.Drawing;
using Microsoft.Win32;
using Sufler.Core;

namespace Sufler.UI;

internal sealed record PopupPalette
(
    Color Background,
    Color Border,
    Color Text,
    Color Hint,
    Color Hover,
    Color Selection,
    Color SelectionText,
    Color SelectionHint
)
{
    public static readonly PopupPalette Light = new
    (
        Color.FromArgb(255, 255, 255),
        Color.FromArgb(200, 200, 200),
        Color.FromArgb(30, 30, 30),
        Color.FromArgb(110, 110, 110),
        Color.FromArgb(238, 242, 248),
        Color.FromArgb(0, 103, 192),
        Color.White,
        Color.FromArgb(214, 230, 247)
    );

    public static readonly PopupPalette Dark = new
    (
        Color.FromArgb(43, 43, 43),
        Color.FromArgb(70, 70, 70),
        Color.FromArgb(240, 240, 240),
        Color.FromArgb(160, 160, 160),
        Color.FromArgb(58, 58, 58),
        Color.FromArgb(0, 95, 184),
        Color.White,
        Color.FromArgb(200, 220, 240)
    );

    private const string PersonalizeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static PopupPalette Current()
    {
        var value = Registry.GetValue(PersonalizeKey, "AppsUseLightTheme", 1);
        return value is int light && light == 0 ? Dark : Light;
    }

    public static Color Accent(SuggestionKind kind)
    {
        return kind switch
        {
            SuggestionKind.Correction => Color.FromArgb(232, 140, 20),
            SuggestionKind.Grammar => Color.FromArgb(22, 163, 110),
            _ => Color.FromArgb(59, 130, 246)
        };
    }
}
