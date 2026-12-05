namespace FarNDone.Core.Input;

/// <summary>
/// Something that can use the PC's mouse and keyboard.
/// Linux and Windows each write their own version (FarNDone.Platform.*);
/// the server only knows this interface, so it never cares which OS it runs on.
/// </summary>
public interface IInputInjector
{
    /// <summary>Moves the cursor relative to where it is now.</summary>
    void MoveMouse(int dx, int dy);

    /// <summary>Presses (down = true) or releases (down = false) a mouse button.</summary>
    void SetMouseButton(MouseButton button, bool down);

    /// <summary>Turns the mouse wheel. Positive = up, negative = down.</summary>
    void Scroll(int steps);

    /// <summary>Presses (down = true) or releases (down = false) a key.</summary>
    void SetKey(Key key, bool down);

    /// <summary>Types a piece of text, as if it was typed on the PC keyboard.</summary>
    void TypeText(string text);
}