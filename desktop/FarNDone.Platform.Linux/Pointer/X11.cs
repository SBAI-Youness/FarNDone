using System.Runtime.InteropServices;

namespace FarNDone.Platform.Linux.Pointer;

/// <summary>
/// The few functions of X11 (the Linux display system used by this desktop) needed to draw the red dot.
/// Three C libraries: libX11 (windows), libXext (the SHAPE extension: round windows)
/// and libXfixes (hiding the normal cursor).
/// </summary>
internal static class X11
{
    private const string LibX11 = "libX11.so.6";
    private const string LibXext = "libXext.so.6";
    private const string LibXfixes = "libXfixes.so.3";

    // XCreateWindow: which fields of WindowAttributes we fill
    public const ulong BackPixel = 1 << 1;          // CWBackPixel
    public const ulong OverrideRedirect = 1 << 9;   // CWOverrideRedirect

    // SHAPE extension
    public const int ShapeBounding = 0; // the visible shape of the window
    public const int ShapeInput = 2;    // where the window receives clicks
    public const int ShapeSet = 0;
    public const int Unsorted = 0;

    /// <summary>XSetWindowAttributes from Xlib.h. "Sequential": the fields are in the same order as in C.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct WindowAttributes
    {
        public nuint BackgroundPixmap;
        public nuint BackgroundPixel;
        public nuint BorderPixmap;
        public nuint BorderPixel;
        public int BitGravity;
        public int WinGravity;
        public int BackingStore;
        public nuint BackingPlanes;
        public nuint BackingPixel;
        public int SaveUnder;
        public nint EventMask;
        public nint DoNotPropagateMask;
        public int OverrideRedirect;
        public nuint Colormap;
        public nuint Cursor;
    }

    /// <summary>XRectangle from Xlib.h.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Rectangle
    {
        public short X;
        public short Y;
        public ushort Width;
        public ushort Height;
    }

    [DllImport(LibX11)]
    public static extern nint XOpenDisplay(string? name);

    [DllImport(LibX11)]
    public static extern int XCloseDisplay(nint display);

    [DllImport(LibX11)]
    public static extern int XDefaultScreen(nint display);

    [DllImport(LibX11)]
    public static extern nuint XRootWindow(nint display, int screen);

    [DllImport(LibX11)]
    public static extern nuint XCreateWindow(nint display, nuint parent, int x, int y, uint width, uint height,
        uint borderWidth, int depth, uint windowClass, nint visual, ulong valueMask, ref WindowAttributes attributes);

    [DllImport(LibX11)]
    public static extern int XDestroyWindow(nint display, nuint window);

    [DllImport(LibX11)]
    public static extern int XMapRaised(nint display, nuint window);

    [DllImport(LibX11)]
    public static extern int XUnmapWindow(nint display, nuint window);

    [DllImport(LibX11)]
    public static extern int XRaiseWindow(nint display, nuint window);

    [DllImport(LibX11)]
    public static extern int XMoveWindow(nint display, nuint window, int x, int y);

    [DllImport(LibX11)]
    public static extern int XQueryPointer(nint display, nuint window, out nuint root, out nuint child,
        out int rootX, out int rootY, out int windowX, out int windowY, out uint mask);

    [DllImport(LibX11)]
    public static extern int XFlush(nint display);

    [DllImport(LibXext)]
    public static extern void XShapeCombineRectangles(nint display, nuint window, int kind, int x, int y,
        Rectangle[] rectangles, int count, int operation, int ordering);

    [DllImport(LibXfixes)]
    public static extern void XFixesHideCursor(nint display, nuint window);

    [DllImport(LibXfixes)]
    public static extern void XFixesShowCursor(nint display, nuint window);
}