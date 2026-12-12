using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Sufler.Core;

namespace Sufler.Input;

// Alternative insertion for apps that mishandle synthetic Unicode keystrokes, and for long texts.
// Only text clipboard content can be restored afterwards.
internal static class ClipboardPaster
{
    private static readonly TimeSpan RestoreDelay = TimeSpan.FromMilliseconds(600);

    public static async Task PasteAsync(CaretEdit edit)
    {
        string? previous = null;
        try
        {
            if (Clipboard.ContainsText())
            {
                previous = Clipboard.GetText();
            }
            Clipboard.SetDataObject(edit.Insert, true, 5, 50);
        }
        catch (ExternalException ex)
        {
            Log.Warn($"Clipboard unavailable, typing instead: {ex.Message}");
            InputInjector.Type(edit);
            return;
        }
        InputInjector.Paste(edit);
        await Task.Delay(RestoreDelay);
        if (previous == null)
        {
            return;
        }
        try
        {
            Clipboard.SetDataObject(previous, true, 5, 50);
        }
        catch (ExternalException ex)
        {
            Log.Warn($"Clipboard was not restored: {ex.Message}");
        }
    }
}
