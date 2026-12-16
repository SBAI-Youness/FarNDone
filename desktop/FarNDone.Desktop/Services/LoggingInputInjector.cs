using FarNDone.Core.Input;

namespace FarNDone.Desktop.Services;

/// <summary>
/// A mouse and keyboard that only write what they would do in the console.
/// Used when the real version cannot run (no /dev/uinput permission, unsupported system):
/// the whole app still works, and you can see every command arrive.
/// </summary>
public sealed class LoggingInputInjector : IInputInjector
{
    public void MoveMouse(int dx, int dy) => Log($"move {dx} {dy}");
    public void SetMouseButton(MouseButton button, bool down) => Log($"mouse {button} {(down ? "down" : "up")}");
    public void Scroll(int steps) => Log($"scroll {steps}");
    public void SetKey(Key key, bool down) => Log($"key {key} {(down ? "down" : "up")}");

    // Only the length: the text could be a password, it must not end up in a log
    public void TypeText(string text) => Log($"text ({text.Length} characters)");

    private static void Log(string action) => Console.WriteLine($"[input] {action}");
}