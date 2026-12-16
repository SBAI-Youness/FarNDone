using FarNDone.Core.Input;
using static FarNDone.Platform.Windows.Input.SendInputApi;

namespace FarNDone.Platform.Windows.Input;

/// <summary>
/// Builds the events for SendInput. It only fills structures and sends nothing,
/// so it can be tested on any system without moving the mouse.
/// </summary>
internal static class WindowsInputs
{
    // Windows counts the wheel in 120ths: one step of a normal mouse wheel is 120
    private const int WheelStep = 120;

    public static SendInputApi.Input Move(int dx, int dy) =>
        Mouse(new MouseData { Dx = dx, Dy = dy, Flags = MouseMove });

    public static SendInputApi.Input Wheel(int steps) =>
        Mouse(new MouseData { Wheel = steps * WheelStep, Flags = MouseWheel });

    public static SendInputApi.Input Button(MouseButton button, bool down) =>
        Mouse(new MouseData { Flags = ButtonFlag(button, down) });

    public static SendInputApi.Input KeyPress(Key key, bool down)
    {
        (ushort virtualKey, bool extended) = For(key);
        return Keyboard(new KeyboardData
        {
            VirtualKey = virtualKey,
            Flags = (extended ? KeyExtended : 0) | (down ? 0 : KeyUp),
        });
    }

    /// <summary>
    /// Press + release for each character. Windows receives the CHARACTER, not a key position,
    /// so é, € and emojis work on every keyboard layout (an emoji is 2 chars, sent one after the other).
    /// </summary>
    public static SendInputApi.Input[] Text(string text)
    {
        var events = new List<SendInputApi.Input>();
        foreach (char character in text)
        {
            if (character is '\n' or '\t')
            {
                // Programs expect the real key here (new line, next field), not a character
                Key key = character == '\n' ? Key.Enter : Key.Tab;
                events.Add(KeyPress(key, true));
                events.Add(KeyPress(key, false));
            }
            else if (!char.IsControl(character)) // other invisible characters are skipped
            {
                events.Add(Character(character, down: true));
                events.Add(Character(character, down: false));
            }
        }
        return events.ToArray();
    }

    /// <summary>The "virtual key" number of each key, from winuser.h, and whether it is an extended key.</summary>
    public static (ushort VirtualKey, bool Extended) For(Key key) => key switch
    {
        Key.ArrowLeft => (0x25, true),
        Key.ArrowUp => (0x26, true),
        Key.ArrowRight => (0x27, true),
        Key.ArrowDown => (0x28, true),
        Key.Escape => (0x1B, false),
        Key.F5 => (0x74, false),
        Key.Space => (0x20, false),
        Key.Enter => (0x0D, false),
        Key.Backspace => (0x08, false),
        Key.Tab => (0x09, false),
        Key.B => (0x42, false),
        Key.MediaNext => (0xB0, true),
        Key.MediaPrevious => (0xB1, true),
        Key.MediaPlayPause => (0xB3, true),
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    private static uint ButtonFlag(MouseButton button, bool down) => button switch
    {
        MouseButton.Left => down ? MouseLeftDown : MouseLeftUp,
        MouseButton.Right => down ? MouseRightDown : MouseRightUp,
        MouseButton.Middle => down ? MouseMiddleDown : MouseMiddleUp,
        _ => throw new ArgumentOutOfRangeException(nameof(button)),
    };

    private static SendInputApi.Input Character(char character, bool down) =>
        Keyboard(new KeyboardData { ScanCode = character, Flags = KeyUnicode | (down ? 0 : KeyUp) });

    private static SendInputApi.Input Mouse(MouseData data) =>
        new() { Type = TypeMouse, Data = new InputData { Mouse = data } };

    private static SendInputApi.Input Keyboard(KeyboardData data) =>
        new() { Type = TypeKeyboard, Data = new InputData { Keyboard = data } };
}