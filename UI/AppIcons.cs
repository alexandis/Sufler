using System;
using System.Drawing;
using System.Windows.Forms;

namespace Sufler.UI;

// The multi-size icon is embedded so each place can take the frame drawn for its size
// (the 16-24 px frames are simplified for the tray).
internal static class AppIcons
{
    private const string ResourceName = "Sufler.ico";

    public static Icon Window { get; } = Load(SystemInformation.IconSize);

    public static Icon Load(Size size)
    {
        using var stream = typeof(AppIcons).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' is missing");
        return new Icon(stream, size);
    }
}
