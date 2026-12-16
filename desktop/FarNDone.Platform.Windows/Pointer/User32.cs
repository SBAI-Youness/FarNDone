using System.Runtime.InteropServices;

namespace FarNDone.Platform.Windows.Pointer;

/// <summary>The Windows functions used to draw the laser dot (from winuser.h, wingdi.h and magnification.h).</summary>
internal static class User32
{
    // Window styles
    public const uint Popup = 0x80000000;         // no title bar, no border
    public const uint Topmost = 0x00000008;       // above the other windows
    public const uint Transparent = 0x00000020;   // clicks go through it...
    public const uint Layered = 0x00080000;       // ...to windows of other programs too
    public const uint ToolWindow = 0x00000080;    // not in the taskbar, not in Alt+Tab
    public const uint NoActivate = 0x08000000;    // never takes the keyboard from the current program

    // SetWindowPos flags
    public const uint NoSize = 0x0001;
    public const uint NoActivatePos = 0x0010;
    public const uint ShowWindowPos = 0x0040;
    public static readonly nint AboveEverything = -1; // HWND_TOPMOST

    public const int Hide = 0;                    // ShowWindow
    public const uint OpaqueAlpha = 2;            // SetLayeredWindowAttributes: use the alpha value
    public const uint AllEvents = 0x04FF;         // MsgWaitForMultipleObjects: wake up for anything
    public const uint WaitForever = 0xFFFFFFFF;
    public const uint RemoveMessage = 1;          // PeekMessage: take the message out of the queue
    public const uint EmptyMessage = 0;           // WM_NULL: does nothing, only wakes the thread up

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Message
    {
        public nint Window;
        public uint Id;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public Point Position;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WindowClass
    {
        public uint Style;
        public nint Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public string? MenuName;
        public string ClassName;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern ushort RegisterClassW(ref WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateWindowExW(uint extendedStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll")]
    public static extern bool SetLayeredWindowAttributes(nint window, uint colorKey, byte alpha, uint flags);

    [DllImport("user32.dll")]
    public static extern int SetWindowRgn(nint window, nint region, bool redraw);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point position);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    public static extern bool PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);

    [DllImport("user32.dll")]
    public static extern nint DispatchMessageW(ref Message message);

    [DllImport("user32.dll")]
    public static extern uint MsgWaitForMultipleObjects(uint count, nint handles, bool waitAll, uint milliseconds, uint wakeMask);

    [DllImport("user32.dll")]
    public static extern bool PostThreadMessageW(uint threadId, uint message, nint wParam, nint lParam);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("gdi32.dll")]
    public static extern nint CreateSolidBrush(uint color);

    [DllImport("gdi32.dll")]
    public static extern nint CreateEllipticRgn(int left, int top, int right, int bottom);

    // The Windows Magnifier library: the only official way to hide the cursor over every program
    [DllImport("magnification.dll")]
    public static extern bool MagInitialize();

    [DllImport("magnification.dll")]
    public static extern bool MagUninitialize();

    [DllImport("magnification.dll")]
    public static extern bool MagShowSystemCursor(bool show);
}