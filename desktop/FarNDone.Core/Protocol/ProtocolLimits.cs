namespace FarNDone.Core.Protocol;

/// <summary>
/// Every number from docs/PROTOCOL.md in one place,
/// so the parser, the server and the tests all use the same values.
/// </summary>
public static class ProtocolLimits
{
    /// <summary>The only protocol version we understand.</summary>
    public const int Version = 1;

    /// <summary>A bigger message is refused before we even read it.</summary>
    public const int MaxMessageBytes = 4096;

    public const int PairingCodeLength = 6;
    public const int MinTokenLength = 32;
    public const int MaxTokenLength = 128;
    public const int MaxDeviceNameLength = 64;

    /// <summary>Mouse move: dx and dy between -1000 and +1000.</summary>
    public const int MaxMove = 1000;

    /// <summary>Scroll: between -100 and +100 steps.</summary>
    public const int MaxScroll = 100;

    /// <summary>Laser pointer: dx and dy between -500 and +500.</summary>
    public const int MaxPointer = 500;

    /// <summary>Text typed on the phone keyboard: 256 characters at most.</summary>
    public const int MaxTextLength = 256;
}