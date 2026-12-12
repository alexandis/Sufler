using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Sufler.Core;
using Sufler.Native;

namespace Sufler.Input;

internal readonly record struct KeyEvent(uint VirtualKey, uint ScanCode, uint Flags, bool IsDown, UIntPtr ExtraInfo);

// Global low-level keyboard hook. Callbacks run on the installing (UI) thread and must stay fast.
internal sealed class KeyboardHook : IDisposable
{
    private readonly NativeMethods.LowLevelHookProc _callback;
    private IntPtr _handle;

    public KeyboardHook()
    {
        _callback = HookCallback;
    }

    // Returns true to swallow the key.
    public Func<KeyEvent, bool>? Handler { get; set; }

    public void Install()
    {
        if (_handle != IntPtr.Zero)
        {
            return;
        }
        _handle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _callback, NativeMethods.GetModuleHandle(null), 0);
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
        var handler = Handler;
        if (code >= 0 && handler != null)
        {
            var data = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
            var message = wParam.ToInt32();
            var isDown = message == NativeMethods.WM_KEYDOWN || message == NativeMethods.WM_SYSKEYDOWN;
            try
            {
                if (handler(new KeyEvent(data.vkCode, data.scanCode, data.flags, isDown, data.dwExtraInfo)))
                {
                    return new IntPtr(1);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Keyboard hook handler failed", ex);
            }
        }
        return NativeMethods.CallNextHookEx(_handle, code, wParam, lParam);
    }
}
