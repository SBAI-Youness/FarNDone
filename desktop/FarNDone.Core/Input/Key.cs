namespace FarNDone.Core.Input;

/// <summary>
/// Every key the PC is ever allowed to press. Nothing else can be pressed:
/// an enum is a closed list, so the phone cannot invent a new key.
/// </summary>
public enum Key
{
    // Keys the phone can send in a "key" message
    ArrowRight,
    ArrowLeft,
    ArrowUp,
    ArrowDown,
    Escape,
    F5,
    Space,
    Enter,
    Backspace,
    Tab,
    B,

    // Keys only the server uses, for "media" messages (the phone cannot send them by name)
    MediaPlayPause,
    MediaNext,
    MediaPrevious,
}