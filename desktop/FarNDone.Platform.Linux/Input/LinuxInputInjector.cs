using FarNDone.Core.Input;
using static FarNDone.Platform.Linux.Input.LinuxKeyCodes;

namespace FarNDone.Platform.Linux.Input;

/// <summary>
/// The real mouse and keyboard on Linux: translates the server's requests
/// into events for the virtual uinput device.
/// </summary>
public sealed class LinuxInputInjector : IInputInjector, IDisposable
{
    private readonly UinputDevice _device;

    /// <summary>Creates the virtual device. Throws if /dev/uinput cannot be used (with a clear message).</summary>
    public LinuxInputInjector()
    {
        _device = new UinputDevice("FarNDone virtual input", AllKeys, [RelX, RelY, RelWheel]);
    }

    public void MoveMouse(int dx, int dy) =>
        _device.Send([new InputEvent(EvRel, RelX, dx), new InputEvent(EvRel, RelY, dy)]);

    public void SetMouseButton(MouseButton button, bool down) =>
        _device.Send([new InputEvent(EvKey, For(button), down ? 1 : 0)]);

    public void Scroll(int steps) =>
        _device.Send([new InputEvent(EvRel, RelWheel, steps)]);

    public void SetKey(Key key, bool down) =>
        _device.Send([new InputEvent(EvKey, For(key), down ? 1 : 0)]);

    public void TypeText(string text)
    {
        foreach (char character in text)
        {
            if (!TryGetCharacter(character, out ushort code, out bool shift))
            {
                continue; // not on a US keyboard: skipped
            }

            var events = new List<InputEvent>();
            if (shift)
            {
                events.Add(new InputEvent(EvKey, LeftShift, 1));
            }
            events.Add(new InputEvent(EvKey, code, 1));
            events.Add(new InputEvent(EvKey, code, 0));
            if (shift)
            {
                events.Add(new InputEvent(EvKey, LeftShift, 0));
            }
            _device.Send(events);
        }
    }

    public void Dispose() => _device.Dispose();
}
