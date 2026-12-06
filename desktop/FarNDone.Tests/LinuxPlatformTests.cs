using System.Buffers.Binary;
using FarNDone.Core.Input;
using FarNDone.Platform.Linux.Audio;
using FarNDone.Platform.Linux.Input;

namespace FarNDone.Tests;

/// <summary>
/// The Linux code without touching the real system: no virtual device is created
/// (that would move your mouse during the tests). We check the numbers and bytes
/// we would send to the kernel, and how wpctl's answers are read.
/// </summary>
public class LinuxPlatformTests
{
    // ----- ioctl numbers: must be exactly the ones of linux/uinput.h -----

    [Fact]
    public void IoctlNumbers_MatchTheKernel()
    {
        Assert.Equal((nuint)0x5501, Ioctl.DeviceCreate);       // UI_DEV_CREATE
        Assert.Equal((nuint)0x5502, Ioctl.DeviceDestroy);      // UI_DEV_DESTROY
        Assert.Equal((nuint)0x405C5503, Ioctl.DeviceSetup);    // UI_DEV_SETUP
        Assert.Equal((nuint)0x40045564, Ioctl.SetEventBit);    // UI_SET_EVBIT
        Assert.Equal((nuint)0x40045565, Ioctl.SetKeyBit);      // UI_SET_KEYBIT
        Assert.Equal((nuint)0x40045566, Ioctl.SetRelativeBit); // UI_SET_RELBIT
    }

    // ----- The bytes of the events -----

    [Fact]
    public void Encode_AddsTheEndOfGroupEvent()
    {
        byte[] bytes = UinputDevice.Encode([new InputEvent(LinuxKeyCodes.EvRel, LinuxKeyCodes.RelX, 12)]);

        // 1 event + 1 SYN_REPORT, 24 bytes each
        Assert.Equal(48, bytes.Length);
        Assert.Equal((LinuxKeyCodes.EvRel, LinuxKeyCodes.RelX, 12), ReadEvent(bytes, 0));
        Assert.Equal((LinuxKeyCodes.EvSyn, LinuxKeyCodes.SynReport, 0), ReadEvent(bytes, 1));
    }

    [Fact]
    public void Encode_NegativeValues()
    {
        byte[] bytes = UinputDevice.Encode([new InputEvent(LinuxKeyCodes.EvRel, LinuxKeyCodes.RelY, -4)]);
        Assert.Equal(-4, ReadEvent(bytes, 0).Value);
    }

    [Fact]
    public void Encode_TimeIsLeftAtZero()
    {
        byte[] bytes = UinputDevice.Encode([new InputEvent(LinuxKeyCodes.EvKey, 30, 1)]);
        Assert.All(bytes[..16], b => Assert.Equal(0, b));
    }

    [Fact]
    public void SetupBlock_HasTheRightSizeAndName()
    {
        byte[] bytes = UinputDevice.SetupBytes("FarNDone virtual input");

        Assert.Equal(92, bytes.Length);
        Assert.Equal(0x06, BinaryPrimitives.ReadUInt16LittleEndian(bytes)); // BUS_VIRTUAL
        Assert.Equal("FarNDone virtual input", System.Text.Encoding.UTF8.GetString(bytes, 8, 22));
        Assert.Equal(0, bytes[8 + 22]); // the C string ends with a zero
    }

    [Fact]
    public void SetupBlock_TooLongName_IsCut_AndStillEndsWithZero()
    {
        byte[] bytes = UinputDevice.SetupBytes(new string('x', 200));

        Assert.Equal(92, bytes.Length);
        Assert.Equal(0, bytes[8 + 79]);
    }

    // ----- Key numbers -----

    [Theory]
    [InlineData(Key.ArrowRight, 106)]
    [InlineData(Key.ArrowLeft, 105)]
    [InlineData(Key.Escape, 1)]
    [InlineData(Key.F5, 63)]
    [InlineData(Key.B, 48)]
    [InlineData(Key.MediaPlayPause, 164)]
    public void Keys_HaveTheirLinuxNumber(Key key, int code) =>
        Assert.Equal(code, LinuxKeyCodes.For(key));

    [Fact]
    public void EveryKey_HasADifferentNumber()
    {
        var codes = Enum.GetValues<Key>().Select(LinuxKeyCodes.For).ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Fact]
    public void MouseButtons_HaveTheirLinuxNumber()
    {
        Assert.Equal(0x110, LinuxKeyCodes.For(MouseButton.Left));
        Assert.Equal(0x111, LinuxKeyCodes.For(MouseButton.Right));
        Assert.Equal(0x112, LinuxKeyCodes.For(MouseButton.Middle));
    }

    [Fact]
    public void AllKeys_ContainsEverythingTheInjectorCanPress()
    {
        // The kernel drops events for keys that were not declared at creation
        var all = LinuxKeyCodes.AllKeys;
        Assert.All(Enum.GetValues<Key>(), key => Assert.Contains(LinuxKeyCodes.For(key), all));
        Assert.All(Enum.GetValues<MouseButton>(), button => Assert.Contains(LinuxKeyCodes.For(button), all));
        Assert.Contains(LinuxKeyCodes.LeftShift, all);
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    // ----- Typing text (US QWERTY layout) -----

    [Theory]
    [InlineData('a', 30, false)]
    [InlineData('A', 30, true)]
    [InlineData('q', 16, false)]
    [InlineData('m', 50, false)]
    [InlineData('1', 2, false)]
    [InlineData('!', 2, true)]
    [InlineData('0', 11, false)]
    [InlineData(' ', 57, false)]
    [InlineData('?', 53, true)]
    [InlineData('\n', 28, false)]
    public void Characters_MapToAKey(char character, int code, bool shift)
    {
        Assert.True(LinuxKeyCodes.TryGetCharacter(character, out ushort actualCode, out bool actualShift));
        Assert.Equal(code, actualCode);
        Assert.Equal(shift, actualShift);
    }

    [Theory]
    [InlineData('é')]
    [InlineData('€')]
    [InlineData('\u0000')]
    public void CharactersNotOnAUsKeyboard_AreSkipped(char character) =>
        Assert.False(LinuxKeyCodes.TryGetCharacter(character, out _, out _));

    [Fact]
    public void EveryPrintableAsciiCharacter_CanBeTyped()
    {
        for (char c = ' '; c <= '~'; c++)
        {
            Assert.True(LinuxKeyCodes.TryGetCharacter(c, out _, out _), $"'{c}' cannot be typed");
        }
    }

    // ----- Reading wpctl's answer -----

    [Theory]
    [InlineData("Volume: 0.55\n", 55, false)]
    [InlineData("Volume: 0.55 [MUTED]\n", 55, true)]
    [InlineData("Volume: 0.00", 0, false)]
    [InlineData("Volume: 1.00", 100, false)]
    [InlineData("Volume: 1.50", 100, false)] // PipeWire allows above 100 %: we show 100
    [InlineData("Volume: 0.333", 33, false)]
    public void WpctlVolume_IsRead(string output, int volume, bool muted)
    {
        var state = LinuxAudioController.ParseVolume(output);

        Assert.NotNull(state);
        Assert.Equal(volume, state.Volume);
        Assert.Equal(muted, state.Muted);
    }

    [Theory]
    [InlineData("")]
    [InlineData("error: no default sink")]
    [InlineData("Volume: abc")]
    [InlineData("Volume: 0,55")] // a comma is not how wpctl writes decimals
    public void UnexpectedWpctlAnswer_GivesNull(string output) =>
        Assert.Null(LinuxAudioController.ParseVolume(output));

    private static (ushort Type, ushort Code, int Value) ReadEvent(byte[] bytes, int index)
    {
        var slot = bytes.AsSpan(index * 24, 24);
        return (BinaryPrimitives.ReadUInt16LittleEndian(slot[16..]),
                BinaryPrimitives.ReadUInt16LittleEndian(slot[18..]),
                BinaryPrimitives.ReadInt32LittleEndian(slot[20..]));
    }
}
