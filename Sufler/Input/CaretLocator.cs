using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using Sufler.Native;

namespace Sufler.Input;

// Finds the caret of the focused window in screen coordinates:
// system caret (classic Win32) -> MSAA caret object (Chromium) -> UI Automation text pattern (Qt, WPF, UWP).
internal static class CaretLocator
{
    private static readonly TimeSpan AccessibilityTimeout = TimeSpan.FromMilliseconds(350);

    public static async Task<Rectangle?> LocateAsync(IntPtr foreground, bool useUiAutomation)
    {
        var windowRect = GetWindowBounds(foreground);
        var caret = FromSystemCaret(foreground, out var focus);
        if (IsPlausible(caret, windowRect))
        {
            return caret;
        }
        var target = focus != IntPtr.Zero ? focus : foreground;
        // Cross-process accessibility calls can hang on a busy target, so they run off the UI thread.
        var lookup = Task.Run(() => FromAccessibility(target, windowRect, useUiAutomation));
        var finished = await Task.WhenAny(lookup, Task.Delay(AccessibilityTimeout));
        return finished == lookup ? await lookup : null;
    }

    private static Rectangle? FromAccessibility(IntPtr target, Rectangle? windowRect, bool useUiAutomation)
    {
        var caret = FromAccessibleCaret(target, windowRect);
        if (caret == null && useUiAutomation)
        {
            caret = FromUiAutomation(windowRect);
        }
        return caret;
    }

    private static Rectangle? FromSystemCaret(IntPtr foreground, out IntPtr focus)
    {
        focus = IntPtr.Zero;
        var threadId = NativeMethods.GetWindowThreadProcessId(foreground, out _);
        var info = new NativeMethods.GUITHREADINFO { cbSize = Marshal.SizeOf<NativeMethods.GUITHREADINFO>() };
        if (!NativeMethods.GetGUIThreadInfo(threadId, ref info))
        {
            return null;
        }
        focus = info.hwndFocus;
        if (info.hwndCaret == IntPtr.Zero || info.rcCaret.Bottom <= info.rcCaret.Top)
        {
            return null;
        }
        var topLeft = new NativeMethods.POINT { X = info.rcCaret.Left, Y = info.rcCaret.Top };
        var bottomRight = new NativeMethods.POINT { X = info.rcCaret.Right, Y = info.rcCaret.Bottom };
        NativeMethods.ClientToScreen(info.hwndCaret, ref topLeft);
        NativeMethods.ClientToScreen(info.hwndCaret, ref bottomRight);
        return Rectangle.FromLTRB(topLeft.X, topLeft.Y, Math.Max(bottomRight.X, topLeft.X + 1), bottomRight.Y);
    }

    private static Rectangle? FromAccessibleCaret(IntPtr window, Rectangle? windowRect)
    {
        object? instance = null;
        try
        {
            var iid = typeof(Accessibility.IAccessible).GUID;
            if (NativeMethods.AccessibleObjectFromWindow(window, NativeMethods.OBJID_CARET, ref iid, out instance) != 0)
            {
                return null;
            }
            if (instance is not Accessibility.IAccessible accessible)
            {
                return null;
            }
            accessible.accLocation(out var left, out var top, out var width, out var height, 0);
            var caret = new Rectangle(left, top, Math.Max(width, 1), height);
            return IsPlausible(caret, windowRect) ? caret : null;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException)
        {
            return null;
        }
        finally
        {
            if (instance != null && Marshal.IsComObject(instance))
            {
                Marshal.ReleaseComObject(instance);
            }
        }
    }

    private static Rectangle? FromUiAutomation(Rectangle? windowRect)
    {
        try
        {
            var element = AutomationElement.FocusedElement;
            if (element == null || !element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern))
            {
                return null;
            }
            var selection = ((TextPattern)pattern).GetSelection();
            if (selection.Length == 0)
            {
                return null;
            }
            var range = selection[0];
            var rectangles = range.GetBoundingRectangles();
            if (rectangles.Length == 0)
            {
                // A collapsed range often has no geometry: measure the character before the caret instead.
                var probe = range.Clone();
                probe.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -1);
                rectangles = probe.GetBoundingRectangles();
            }
            if (rectangles.Length == 0)
            {
                return null;
            }
            var last = rectangles[^1];
            var caret = new Rectangle((int)last.Right, (int)last.Top, 1, (int)Math.Max(1, last.Height));
            return IsPlausible(caret, windowRect) ? caret : null;
        }
        catch (Exception)
        {
            // Providers throw many different exception types (element gone, COM errors, timeouts).
            return null;
        }
    }

    private static Rectangle? GetWindowBounds(IntPtr window)
    {
        if (window == IntPtr.Zero || !NativeMethods.GetWindowRect(window, out var rect))
        {
            return null;
        }
        return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
    }

    // Rejects stale or hidden carets, which some frameworks leave at (0,0) or outside the window.
    private static bool IsPlausible(Rectangle? caret, Rectangle? windowRect)
    {
        if (caret is not { } rect || rect.Height <= 0 || (rect.X == 0 && rect.Y == 0))
        {
            return false;
        }
        if (windowRect is not { } window)
        {
            return true;
        }
        window.Inflate(4, 4);
        return window.Contains(rect.Location);
    }
}
