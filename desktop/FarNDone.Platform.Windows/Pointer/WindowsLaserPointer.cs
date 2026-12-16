using System.Runtime.InteropServices;
using FarNDone.Core.Input;

namespace FarNDone.Platform.Windows.Pointer;

/// <summary>
/// The red laser dot on Windows. Same idea as the X11 version:
/// - a tiny red window cut into a circle, above every other window, that lets clicks go through;
/// - while it is shown, the normal arrow is hidden and the dot follows the cursor.
///
/// One background thread does all the work: on Windows, a window belongs to the thread that
/// created it, and that thread must keep reading the window's messages.
/// </summary>
public sealed class WindowsLaserPointer : ILaserPointer, IDisposable
{
    private const int Diameter = 22;            // at 100 % screen scaling
    private const uint Red = 0x002A2AFF;        // Windows writes colors as 0x00BBGGRR
    private const uint FrameMs = 8;

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new(false);
    private uint _threadId;
    private int _createError;
    private nint _dot;
    private int _size;
    private volatile bool _wanted;
    private volatile bool _stopping;

    /// <summary>Throws InvalidOperationException if the dot cannot be created.</summary>
    public WindowsLaserPointer()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Laser pointer" };
        _thread.Start();
        _started.Wait();
        if (_dot == 0)
        {
            throw new InvalidOperationException($"Cannot create the laser dot window (error {_createError})");
        }
    }

    public void Show()
    {
        _wanted = true;
        WakeUp();
    }

    public void Hide()
    {
        _wanted = false;
        WakeUp();
    }

    public void Dispose()
    {
        _stopping = true;
        WakeUp();
        _thread.Join(TimeSpan.FromSeconds(1));
    }

    private void WakeUp() => User32.PostThreadMessageW(_threadId, User32.EmptyMessage, 0, 0);

    private void Run()
    {
        _threadId = User32.GetCurrentThreadId();
        _dot = CreateDot();
        _createError = Marshal.GetLastPInvokeError();
        // If this fails, the arrow simply stays visible on the dot.
        // Windows undoes the hiding by itself when the app ends, even after a crash.
        bool canHideCursor = _dot != 0 && User32.MagInitialize();
        _started.Set();
        if (_dot == 0)
        {
            return;
        }

        bool visible = false;
        while (!_stopping)
        {
            // Give Windows the messages of our window; DefWindowProc paints it red
            while (User32.PeekMessageW(out User32.Message message, 0, 0, 0, User32.RemoveMessage))
            {
                User32.DispatchMessageW(ref message);
            }

            if (_wanted)
            {
                FollowCursor();
            }
            if (_wanted != visible)
            {
                visible = !visible;
                if (!visible)
                {
                    User32.ShowWindow(_dot, User32.Hide);
                }
                if (canHideCursor)
                {
                    User32.MagShowSystemCursor(!visible);
                }
            }

            // Shown: follow the cursor. Hidden: sleep until WakeUp() or a message from Windows.
            User32.MsgWaitForMultipleObjects(0, 0, false, visible ? FrameMs : User32.WaitForever, User32.AllEvents);
        }

        if (canHideCursor)
        {
            User32.MagShowSystemCursor(true);
            User32.MagUninitialize();
        }
        User32.DestroyWindow(_dot);
    }

    /// <summary>Centers the dot on the cursor's tip, and puts it back above any window opened since.</summary>
    private void FollowCursor()
    {
        if (User32.GetCursorPos(out User32.Point cursor))
        {
            User32.SetWindowPos(_dot, User32.AboveEverything, cursor.X - _size / 2, cursor.Y - _size / 2, 0, 0,
                User32.NoSize | User32.NoActivatePos | User32.ShowWindowPos);
        }
    }

    private nint CreateDot()
    {
        // Bigger on high-resolution screens (96 = the DPI of a screen at 100 %)
        _size = Diameter * (int)User32.GetDpiForSystem() / 96;

        var windowClass = new User32.WindowClass
        {
            ClassName = "FarNDoneLaser",
            Background = User32.CreateSolidBrush(Red),
            // Windows' own default behavior is all we need: it fills the window with Background
            Procedure = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"),
        };
        User32.RegisterClassW(ref windowClass);

        nint dot = User32.CreateWindowExW(
            User32.Topmost | User32.Transparent | User32.Layered | User32.ToolWindow | User32.NoActivate,
            windowClass.ClassName, "FarNDone laser", User32.Popup, 0, 0, _size, _size, 0, 0, 0, 0);
        if (dot != 0)
        {
            // A layered window stays invisible until we give it an opacity (255 = fully opaque)
            User32.SetLayeredWindowAttributes(dot, 0, 255, User32.OpaqueAlpha);
            // "+ 1": the right and bottom edges of a region are not included
            User32.SetWindowRgn(dot, User32.CreateEllipticRgn(0, 0, _size + 1, _size + 1), false);
        }
        return dot;
    }
}