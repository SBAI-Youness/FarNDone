using System.Runtime.InteropServices;

namespace FarNDone.Platform.Windows.Input;

/// <summary>
/// SendInput, the Windows function that adds mouse and keyboard events to the system,
/// and the structures it reads. They must have exactly the same layout as in the Windows
/// header winuser.h, because Windows reads them directly from memory.
/// </summary>
internal static class SendInputApi
{
    // Which kind of event an Input holds
    public const uint TypeMouse = 0;
    public const uint TypeKeyboard = 1;

    // Mouse flags
    public const uint MouseMove = 0x0001;       // without the "absolute" flag: relative to the cursor
    public const uint MouseLeftDown = 0x0002;
    public const uint MouseLeftUp = 0x0004;
    public const uint MouseRightDown = 0x0008;
    public const uint MouseRightUp = 0x0010;
    public const uint MouseMiddleDown = 0x0020;
    public const uint MouseMiddleUp = 0x0040;
    public const uint MouseWheel = 0x0800;

    // Keyboard flags
    public const uint KeyExtended = 0x0001;     // arrows and media keys (the keys added after the first PCs)
    public const uint KeyUp = 0x0002;
    public const uint KeyUnicode = 0x0004;      // "type this character", whatever the keyboard layout

    /// <summary>Returns how many events were accepted: fewer than "count" means Windows blocked them.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint count, Input[] inputs, int inputSize);

    /// <summary>One event: its type, then EITHER the mouse data or the keyboard data.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Input
    {
        public uint Type;
        public InputData Data;
    }

    // Both fields start at byte 0: they share the same memory (a C "union")
    [StructLayout(LayoutKind.Explicit)]
    public struct InputData
    {
        [FieldOffset(0)] public MouseData Mouse;
        [FieldOffset(0)] public KeyboardData Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseData
    {
        public int Dx;
        public int Dy;
        public int Wheel;
        public uint Flags;
        public uint Time;       // 0: Windows fills it
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KeyboardData
    {
        public ushort VirtualKey;
        public ushort ScanCode; // holds the character when KeyUnicode is used
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }
}