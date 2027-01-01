using System;
using System.IO;
using System.Runtime.InteropServices;
using Godot;

/// <summary>
///   Hands focused text entry to the Windows IME. Only the user's hold gesture requests Right Alt.
///   The application never changes input methods or reads the clipboard.
/// </summary>
internal sealed class ClassroomDictation
{
    private const byte RightAlt = 0xA5;
    private const byte Extended = 1;
    private const byte KeyUp = 2;

    private double elapsed;
    private bool waiting;
    private bool pressed;

    public void Begin()
    {
        End();
        if (!OperatingSystem.IsWindows())
            return;

        string directory = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
        if (!File.Exists(Path.Combine(directory, "DoubaoIme", "conf", "config.json")))
            return;

        waiting = true;
        elapsed = 0;
    }

    public void Tick(LineEdit input, double delta)
    {
        if (!waiting && !pressed)
            return;

        elapsed += delta;
        if (!input.HasFocus() || !input.IsVisibleInTree() || !input.GetWindow().HasFocus() || elapsed > 25)
        {
            End();
            return;
        }

        if (!waiting || elapsed < 0.28)
            return;

        waiting = false;
        if (NativeMethods.GetAsyncKeyState(RightAlt) < 0)
            return;

        NativeMethods.SendKey(RightAlt, 0x38, Extended, 0);
        pressed = true;
    }

    public void End()
    {
        waiting = false;
        if (!pressed)
            return;

        pressed = false;
        NativeMethods.SendKey(RightAlt, 0x38, Extended | KeyUp, 0);
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll", EntryPoint = "keybd_event")]
        internal static extern void SendKey(byte key, byte scanCode, uint flags, nuint extra);

        [DllImport("user32.dll")]
        internal static extern short GetAsyncKeyState(int key);
    }
}
