using FarNDone.Core.Input;

namespace FarNDone.Platform.Linux.Input;

/// <summary>
/// The numbers Linux uses for keys, buttons and mouse axes.
/// They come from the kernel file linux/input-event-codes.h.
/// </summary>
public static class LinuxKeyCodes
{
    // Event types
    public const ushort EvSyn = 0; // "end of a group of events"
    public const ushort EvKey = 1; // a key or a button
    public const ushort EvRel = 2; // a relative movement (mouse, wheel)

    public const ushort SynReport = 0;

    // Relative axes
    public const ushort RelX = 0;
    public const ushort RelY = 1;
    public const ushort RelWheel = 8;

    public const ushort LeftShift = 42;

    // Which key types each character. Static fields are filled from top to bottom,
    // so this one must stay ABOVE AllKeys, which uses it.
    private static readonly Dictionary<char, (ushort Code, bool Shift)> Characters = BuildCharacters();

    public static ushort For(Key key) => key switch
    {
        Key.ArrowRight => 106,
        Key.ArrowLeft => 105,
        Key.ArrowUp => 103,
        Key.ArrowDown => 108,
        Key.Escape => 1,
        Key.F5 => 63,
        Key.Space => 57,
        Key.Enter => 28,
        Key.Backspace => 14,
        Key.Tab => 15,
        Key.B => 48,
        Key.MediaPlayPause => 164,
        Key.MediaNext => 163,
        Key.MediaPrevious => 165,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    public static ushort For(MouseButton button) => button switch
    {
        MouseButton.Left => 0x110,
        MouseButton.Right => 0x111,
        MouseButton.Middle => 0x112,
        _ => throw new ArgumentOutOfRangeException(nameof(button)),
    };

    /// <summary>
    /// Which key (and whether Shift is needed) types this character.
    /// Linux receives KEY POSITIONS, not letters: this table assumes a US QWERTY keyboard layout.
    /// Characters not on that keyboard (é, emojis...) return false and are skipped.
    /// </summary>
    public static bool TryGetCharacter(char character, out ushort code, out bool shift)
    {
        if (Characters.TryGetValue(character, out var key))
        {
            (code, shift) = key;
            return true;
        }
        (code, shift) = (0, false);
        return false;
    }

    /// <summary>Every key and button the virtual device must declare before it is created.</summary>
    public static IReadOnlyList<ushort> AllKeys { get; } = Enum.GetValues<Key>().Select(For)
        .Concat(Enum.GetValues<MouseButton>().Select(For))
        .Concat(Characters.Values.Select(key => key.Code))
        .Append(LeftShift)
        .Distinct()
        .ToList();

    private static Dictionary<char, (ushort Code, bool Shift)> BuildCharacters()
    {
        var map = new Dictionary<char, (ushort Code, bool Shift)>();

        // One keyboard row at a time: the characters without Shift, with Shift, and the first key number.
        // On a keyboard the keys of a row have numbers that follow each other.
        void AddRow(string plain, string shifted, ushort firstCode)
        {
            for (int i = 0; i < plain.Length; i++)
            {
                map[plain[i]] = ((ushort)(firstCode + i), false);
                map[shifted[i]] = ((ushort)(firstCode + i), true);
            }
        }

        AddRow("1234567890-=", "!@#$%^&*()_+", 2);
        AddRow("qwertyuiop[]", "QWERTYUIOP{}", 16);
        AddRow("asdfghjkl;'`", "ASDFGHJKL:\"~", 30);
        AddRow("\\zxcvbnm,./", "|ZXCVBNM<>?", 43);
        map[' '] = (57, false);
        map['\n'] = (28, false);
        map['\t'] = (15, false);
        return map;
    }
}
