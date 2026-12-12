using System;
using Sufler.Native;

namespace Sufler.Input;

internal enum KeyTranslationKind
{
    None,
    Text,
    DeadKey
}

internal readonly record struct KeyTranslation(KeyTranslationKind Kind, string Text, char DeadChar)
{
    public static readonly KeyTranslation None = new(KeyTranslationKind.None, string.Empty, '\0');
}

// Converts a key press into the characters the target window will receive, using that window's layout.
internal sealed class KeyTranslator
{
    // Bit 2: do not change the keyboard state, so pending dead keys of the target app stay intact
    // (Windows 10 1607+).
    private const uint DoNotChangeKeyboardState = 0x4;
    private const byte Pressed = 0x80;
    private const byte Toggled = 0x01;

    private readonly byte[] _keyState = new byte[256];
    private readonly char[] _output = new char[16];

    public KeyTranslation Translate(uint virtualKey, uint scanCode, Modifiers modifiers, IntPtr layout)
    {
        Array.Clear(_keyState);
        if (modifiers.Shift)
        {
            _keyState[VirtualKeys.Shift] = Pressed;
            _keyState[modifiers.LeftShift ? VirtualKeys.LeftShift : VirtualKeys.RightShift] = Pressed;
        }
        if (modifiers.CapsLock)
        {
            _keyState[VirtualKeys.Capital] = Toggled;
        }
        if (modifiers.AltGr)
        {
            _keyState[VirtualKeys.Control] = Pressed;
            _keyState[VirtualKeys.LeftControl] = Pressed;
            _keyState[VirtualKeys.Menu] = Pressed;
            _keyState[VirtualKeys.RightMenu] = Pressed;
        }
        var count = NativeMethods.ToUnicodeEx(virtualKey, scanCode, _keyState, _output, _output.Length, DoNotChangeKeyboardState, layout);
        if (count < 0)
        {
            return new KeyTranslation(KeyTranslationKind.DeadKey, string.Empty, _output[0]);
        }
        if (count == 0)
        {
            return KeyTranslation.None;
        }
        var text = new string(_output, 0, Math.Min(count, _output.Length));
        foreach (var c in text)
        {
            if (char.IsControl(c))
            {
                return KeyTranslation.None;
            }
        }
        return new KeyTranslation(KeyTranslationKind.Text, text, '\0');
    }
}
