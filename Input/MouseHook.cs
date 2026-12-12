using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using Sufler.Core;
using Sufler.Native;

namespace Sufler.Input;

// Reports mouse clicks: a click may move the caret, so the typed-text mirror becomes invalid,
// and a click inside a word is a request to see suggestions for it.
internal sealed class MouseHook : IDisposable
{
    private readonly NativeMethods.LowLevelHookProc _callback;
    private IntPtr _handle;

    public MouseHook()
    {
        _callback = HookCallback;
    }

    public Action<Point>? ButtonDown { get; set; }

    public Action<Point>? LeftButtonUp { get; set; }

    public void Install()
    {
        if (_handle != IntPtr.Zero)
        {
            return;
        }
        _handle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _callback, NativeMethods.GetModuleHandle(null), 0);
        if (_handle == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_handle);
            _handle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var message = wParam.ToInt32();
            var handler = IsButtonDown(message) ? ButtonDown : message == NativeMethods.WM_LBUTTONUP ? LeftButtonUp : null;
            if (handler != null)
            {
                var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                try
                {
                    handler(new Point(data.pt.X, data.pt.Y));
                }
                catch (Exception ex)
                {
                    Log.Error("Mouse hook handler failed", ex);
                }
            }
        }
        return NativeMethods.CallNextHookEx(_handle, code, wParam, lParam);
    }

    private static bool IsButtonDown(int message)
    {
        return message is NativeMethods.WM_LBUTTONDOWN
            or NativeMethods.WM_RBUTTONDOWN
            or NativeMethods.WM_MBUTTONDOWN
            or NativeMethods.WM_XBUTTONDOWN;
    }
}
