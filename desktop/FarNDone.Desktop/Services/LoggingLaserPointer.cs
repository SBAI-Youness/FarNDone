using FarNDone.Core.Input;

namespace FarNDone.Desktop.Services;

/// <summary>
/// No red dot, only a line in the console. Used where the dot cannot be drawn yet
/// (Wayland desktops, Windows). The gyroscope still moves the normal cursor there.
/// </summary>
public sealed class LoggingLaserPointer : ILaserPointer
{
    public void Show() => Console.WriteLine("[laser] on");
    public void Hide() => Console.WriteLine("[laser] off");
}