using Sufler.Native;

namespace Sufler.Input;

internal readonly record struct Modifiers
(
    bool LeftShift,
    bool RightShift,
    bool LeftCtrl,
    bool RightCtrl,
    bool LeftAlt,
    bool RightAlt,
    bool Win,
    bool CapsLock
)
{
    public bool Shift => LeftShift || RightShift;

    public bool Ctrl => LeftCtrl || RightCtrl;

    // Windows reports AltGr as LeftCtrl + RightAlt.
    public bool AltGr => RightAlt && LeftCtrl;

    public bool PlainCtrl => Ctrl && !AltGr;

    public bool PlainAlt => LeftAlt || (RightAlt && !LeftCtrl);

    public bool IsShortcut => Win || PlainCtrl || PlainAlt;

    // Modifiers pressed before the current key are already reflected in the async key state.
    public static Modifiers Capture(bool capsLock)
    {
        return new Modifiers
        (
            IsDown(VirtualKeys.LeftShift),
            IsDown(VirtualKeys.RightShift),
            IsDown(VirtualKeys.LeftControl),
            IsDown(VirtualKeys.RightControl),
            IsDown(VirtualKeys.LeftMenu),
            IsDown(VirtualKeys.RightMenu),
            IsDown(VirtualKeys.LeftWin) || IsDown(VirtualKeys.RightWin),
            capsLock
        );
    }

    public static bool IsModifierKey(uint virtualKey)
    {
        return virtualKey is VirtualKeys.Shift or VirtualKeys.Control or VirtualKeys.Menu
            or VirtualKeys.LeftShift or VirtualKeys.RightShift
            or VirtualKeys.LeftControl or VirtualKeys.RightControl
            or VirtualKeys.LeftMenu or VirtualKeys.RightMenu
            or VirtualKeys.LeftWin or VirtualKeys.RightWin
            or VirtualKeys.Capital or VirtualKeys.NumLock or VirtualKeys.Scroll;
    }

    private static bool IsDown(uint virtualKey)
    {
        return (NativeMethods.GetAsyncKeyState((int)virtualKey) & 0x8000) != 0;
    }
}
