using System;
using Sufler.Core;
using Sufler.Native;

namespace Sufler.Input;

// Reports foreground window changes that happen without typing (Start menu, mouse, notifications).
internal sealed class ForegroundWatcher : IDisposable
{
    private readonly NativeMethods.WinEventProc _callback;
    private IntPtr _handle;

    public ForegroundWatcher()
    {
        _callback = OnWinEvent;
    }

    public Action<IntPtr>? Changed { get; set; }

    public void Install()
    {
        if (_handle != IntPtr.Zero)
        {
            return;
        }
        var flags = NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS;
        var foreground = NativeMethods.EVENT_SYSTEM_FOREGROUND;
        _handle = NativeMethods.SetWinEventHook(foreground, foreground, IntPtr.Zero, _callback, 0, 0, flags);
        if (_handle == IntPtr.Zero)
        {
            Log.Warn("Foreground event hook was not installed");
        }
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_handle);
            _handle = IntPtr.Zero;
        }
    }

    private void OnWinEvent(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint threadId, uint time)
    {
        try
        {
            Changed?.Invoke(window);
        }
        catch (Exception ex)
        {
            Log.Error("Foreground handler failed", ex);
        }
    }
}
