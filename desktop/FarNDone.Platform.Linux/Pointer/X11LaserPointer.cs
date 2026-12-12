using FarNDone.Core.Input;

namespace FarNDone.Platform.Linux.Pointer;

/// <summary>
/// The red laser dot on Linux desktops that use X11.
///
/// How it works:
/// - a tiny window, cut into a circle (SHAPE extension) and painted red. A shaped window needs no
///   transparency, so it works even without a "compositor";
/// - it lets every click go through it (its "input shape" is empty), and the window manager
///   leaves it alone (override-redirect: no title bar, never in the window list);
/// - while it is shown, the normal arrow is hidden (XFixes), and the dot follows the cursor.
///   The gyroscope still moves the real cursor ("ptr" messages); the dot just sits on it.
///
/// One background thread does all the X11 work: Xlib must not be used by two threads at once.
/// If the app crashes, X11 shows the normal cursor again by itself (the hiding belongs to our connection).
/// </summary>
public sealed class X11LaserPointer : ILaserPointer, IDisposable
{
    private const int Diameter = 22;
    private const uint Red = 0xFF2A2A;          // 0xRRGGBB
    private const int FrameMs = 8;              // ~120 position updates per second: smooth
    private const int RaiseEveryFrames = 25;    // a new window may open on top: come back above it

    private readonly nint _display;
    private readonly nuint _root;
    private readonly nuint _dot;
    private readonly Thread _thread;
    private readonly AutoResetEvent _wake = new(false);
    private volatile bool _wanted;
    private volatile bool _stopping;

    /// <summary>Throws if there is no X11 display (for example on a Wayland desktop).</summary>
    public X11LaserPointer()
    {
        _display = X11.XOpenDisplay(null); // null = the $DISPLAY of this session
        if (_display == 0)
        {
            throw new InvalidOperationException("Cannot open the X11 display");
        }
        _root = X11.XRootWindow(_display, X11.XDefaultScreen(_display));
        _dot = CreateDot();

        _thread = new Thread(Run) { IsBackground = true, Name = "Laser pointer" };
        _thread.Start();
    }

    public void Show()
    {
        _wanted = true;
        _wake.Set();
    }

    public void Hide()
    {
        _wanted = false;
        _wake.Set();
    }

    public void Dispose()
    {
        _stopping = true;
        _wake.Set();
        _thread.Join(TimeSpan.FromSeconds(1));
        _wake.Dispose();
    }

    private nuint CreateDot()
    {
        var attributes = new X11.WindowAttributes { BackgroundPixel = Red, OverrideRedirect = 1 };
        nuint window = X11.XCreateWindow(_display, _root, 0, 0, Diameter, Diameter, 0,
            depth: 0, windowClass: 1, visual: 0, X11.BackPixel | X11.OverrideRedirect, ref attributes);

        // Visible shape: a circle. Clickable shape: nothing at all, so clicks go to the window below.
        X11.Rectangle[] circle = CircleRows(Diameter);
        X11.XShapeCombineRectangles(_display, window, X11.ShapeBounding, 0, 0, circle, circle.Length, X11.ShapeSet, X11.Unsorted);
        X11.XShapeCombineRectangles(_display, window, X11.ShapeInput, 0, 0, [], 0, X11.ShapeSet, X11.Unsorted);
        return window;
    }

    /// <summary>A circle drawn as one horizontal line of pixels per row (like coloring a disc row by row).</summary>
    internal static X11.Rectangle[] CircleRows(int diameter)
    {
        double radius = diameter / 2.0;
        var rows = new X11.Rectangle[diameter];
        for (int y = 0; y < diameter; y++)
        {
            double fromCenter = y + 0.5 - radius;                   // vertical distance of this row
            double half = Math.Sqrt(radius * radius - fromCenter * fromCenter); // Pythagoras
            int left = (int)Math.Round(radius - half);
            rows[y] = new X11.Rectangle
            {
                X = (short)left,
                Y = (short)y,
                Width = (ushort)(diameter - 2 * left),
                Height = 1,
            };
        }
        return rows;
    }

    private void Run()
    {
        bool visible = false;
        int frame = 0;
        int lastX = int.MinValue;
        int lastY = int.MinValue;

        while (!_stopping)
        {
            if (_wanted && !visible)
            {
                X11.XFixesHideCursor(_display, _root);
                X11.XMapRaised(_display, _dot);
                visible = true;
            }
            else if (!_wanted && visible)
            {
                X11.XUnmapWindow(_display, _dot);
                X11.XFixesShowCursor(_display, _root);
                visible = false;
            }

            if (visible)
            {
                X11.XQueryPointer(_display, _root, out _, out _, out int x, out int y, out _, out _, out _);
                if (x != lastX || y != lastY)
                {
                    // Centered on the cursor's tip
                    X11.XMoveWindow(_display, _dot, x - Diameter / 2, y - Diameter / 2);
                    lastX = x;
                    lastY = y;
                }
                if (++frame % RaiseEveryFrames == 0)
                {
                    X11.XRaiseWindow(_display, _dot);
                }
            }
            X11.XFlush(_display);

            // Shown: follow the cursor. Hidden: sleep until Show() or Dispose() wakes us up.
            if (visible)
            {
                Thread.Sleep(FrameMs);
            }
            else
            {
                _wake.WaitOne();
            }
        }

        if (visible)
        {
            X11.XFixesShowCursor(_display, _root);
        }
        X11.XDestroyWindow(_display, _dot);
        X11.XCloseDisplay(_display);
    }
}