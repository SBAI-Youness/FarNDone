using FarNDone.Core.Input;

namespace FarNDone.Core.Protocol;

/// <summary>
/// Every message the phone can send, already checked by <see cref="MessageParser"/>.
/// When the server holds one of these, all its values are known to be valid.
/// </summary>
public abstract record ClientMessage;

/// <summary>First pairing: the 6-digit code shown on the PC.</summary>
public sealed record AuthWithCodeMessage(string Code, string Device) : ClientMessage;

/// <summary>Reconnection: the token the PC gave the phone at pairing.</summary>
public sealed record AuthWithTokenMessage(string Token, string Device) : ClientMessage
{
    // A record prints all its values by default. The token is a secret,
    // so if this message ever ends up in a log, the token must not be in it.
    public override string ToString() => $"AuthWithTokenMessage {{ Device = {Device} }}";
}

public sealed record MoveMessage(int Dx, int Dy) : ClientMessage;

/// <summary>Count is 1 (single click) or 2 (double click).</summary>
public sealed record ClickMessage(MouseButton Button, int Count) : ClientMessage;

/// <summary>Holds a mouse button down or releases it (for drag and drop).</summary>
public sealed record ButtonMessage(MouseButton Button, bool Down) : ClientMessage;

/// <summary>Dy is positive to scroll up, negative to scroll down.</summary>
public sealed record ScrollMessage(int Dy) : ClientMessage;

public sealed record KeyMessage(Key Key, bool Down) : ClientMessage;

public sealed record TextMessage(string Text) : ClientMessage;

public sealed record MediaMessage(MediaCommand Command) : ClientMessage;

public sealed record SlideMessage(SlideCommand Command) : ClientMessage;

/// <summary>Laser pointer movement from the phone's gyroscope.</summary>
public sealed record PointerMessage(int Dx, int Dy) : ClientMessage;

/// <summary>The laser pointer button was pressed (On = true) or released: show or hide the red dot.</summary>
public sealed record LaserMessage(bool On) : ClientMessage;

public sealed record PingMessage(int Id) : ClientMessage;