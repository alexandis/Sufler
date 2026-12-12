using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Sufler.Core;
using Sufler.Native;

namespace Sufler.Input;

// Types into the focused window. Our own events carry Signature so the keyboard hook skips them.
internal static class InputInjector
{
    public static readonly UIntPtr Signature = new(0x5355464C);

    public static void Type(EditPlan plan)
    {
        var inputs = new List<NativeMethods.INPUT>(plan.Backspaces * 2 + plan.Insert.Length * 2);
        AddBackspaces(inputs, plan.Backspaces);
        foreach (var c in plan.Insert)
        {
            inputs.Add(KeyInput(0, c, NativeMethods.KEYEVENTF_UNICODE));
            inputs.Add(KeyInput(0, c, NativeMethods.KEYEVENTF_UNICODE | NativeMethods.KEYEVENTF_KEYUP));
        }
        Send(inputs);
    }

    public static void BackspacesAndPaste(int backspaces)
    {
        var inputs = new List<NativeMethods.INPUT>(backspaces * 2 + 4);
        AddBackspaces(inputs, backspaces);
        inputs.Add(VirtualKeyInput(VirtualKeys.Control, 0));
        inputs.Add(VirtualKeyInput(VirtualKeys.V, 0));
        inputs.Add(VirtualKeyInput(VirtualKeys.V, NativeMethods.KEYEVENTF_KEYUP));
        inputs.Add(VirtualKeyInput(VirtualKeys.Control, NativeMethods.KEYEVENTF_KEYUP));
        Send(inputs);
    }

    private static void AddBackspaces(List<NativeMethods.INPUT> inputs, int count)
    {
        for (var i = 0; i < count; i++)
        {
            inputs.Add(VirtualKeyInput(VirtualKeys.Back, 0));
            inputs.Add(VirtualKeyInput(VirtualKeys.Back, NativeMethods.KEYEVENTF_KEYUP));
        }
    }

    private static NativeMethods.INPUT VirtualKeyInput(uint virtualKey, uint flags)
    {
        var scanCode = (ushort)NativeMethods.MapVirtualKey(virtualKey, NativeMethods.MAPVK_VK_TO_VSC);
        return KeyInput((ushort)virtualKey, scanCode, flags);
    }

    private static NativeMethods.INPUT KeyInput(ushort virtualKey, ushort scanCode, uint flags)
    {
        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = virtualKey,
                    wScan = scanCode,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = Signature
                }
            }
        };
    }

    private static void Send(List<NativeMethods.INPUT> inputs)
    {
        if (inputs.Count == 0)
        {
            return;
        }
        var array = inputs.ToArray();
        var sent = NativeMethods.SendInput((uint)array.Length, array, Marshal.SizeOf<NativeMethods.INPUT>());
        if (sent != array.Length)
        {
            Log.Warn($"SendInput sent {sent} of {array.Length} events, error {Marshal.GetLastWin32Error()}");
        }
    }
}
