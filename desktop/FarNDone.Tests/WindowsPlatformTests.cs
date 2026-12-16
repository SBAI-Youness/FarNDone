using System.Runtime.InteropServices;
using FarNDone.Core.Input;
using FarNDone.Platform.Windows.Audio;
using FarNDone.Platform.Windows.Input;

namespace FarNDone.Tests;

/// <summary>
/// The Windows code without calling Windows, so these tests also run on Linux.
/// We check the events we would give to SendInput, and the volume steps.
/// </summary>
public class WindowsPlatformTests
{
    [Fact]
    public void InputStructure_HasTheSizeWindowsExpects()
    {
        // 40 bytes on 64-bit Windows. With another size, SendInput refuses every event.
        Assert.Equal(40, Marshal.SizeOf<SendInputApi.Input>());
        Assert.Equal(8, Marshal.OffsetOf<SendInputApi.Input>(nameof(SendInputApi.Input.Data)).ToInt32());
    }

    // ----- Mouse -----

    [Fact]
    public void Move_IsRelative()
    {
        var input = WindowsInputs.Move(12, -4);

        Assert.Equal(0u, input.Type); // INPUT_MOUSE
        Assert.Equal(12, input.Data.Mouse.Dx);
        Assert.Equal(-4, input.Data.Mouse.Dy);
        Assert.Equal(0x0001u, input.Data.Mouse.Flags); // MOVE without ABSOLUTE (0x8000)
    }

    [Theory]
    [InlineData(1, 120)]
    [InlineData(-3, -360)]
    public void Wheel_OneStepIs120(int steps, int expected) =>
        Assert.Equal(expected, WindowsInputs.Wheel(steps).Data.Mouse.Wheel);

    [Theory]
    [InlineData(MouseButton.Left, true, 0x0002)]
    [InlineData(MouseButton.Left, false, 0x0004)]
    [InlineData(MouseButton.Right, true, 0x0008)]
    [InlineData(MouseButton.Right, false, 0x0010)]
    [InlineData(MouseButton.Middle, true, 0x0020)]
    [InlineData(MouseButton.Middle, false, 0x0040)]
    public void Buttons_HaveTheirWindowsFlag(MouseButton button, bool down, uint flag) =>
        Assert.Equal(flag, WindowsInputs.Button(button, down).Data.Mouse.Flags);

    // ----- Keys -----

    [Theory]
    [InlineData(Key.ArrowRight, 0x27)]
    [InlineData(Key.ArrowLeft, 0x25)]
    [InlineData(Key.Escape, 0x1B)]
    [InlineData(Key.F5, 0x74)]
    [InlineData(Key.B, 0x42)]
    [InlineData(Key.MediaPlayPause, 0xB3)]
    public void Keys_HaveTheirWindowsNumber(Key key, int virtualKey) =>
        Assert.Equal(virtualKey, WindowsInputs.For(key).VirtualKey);

    [Fact]
    public void EveryKey_HasADifferentNumber()
    {
        var codes = Enum.GetValues<Key>().Select(key => WindowsInputs.For(key).VirtualKey).ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Fact]
    public void KeyPress_DownThenUp()
    {
        Assert.Equal(1u, WindowsInputs.KeyPress(Key.F5, true).Type); // INPUT_KEYBOARD
        Assert.Equal(0u, WindowsInputs.KeyPress(Key.F5, true).Data.Keyboard.Flags);
        Assert.Equal(0x0002u, WindowsInputs.KeyPress(Key.F5, false).Data.Keyboard.Flags);
        // An arrow is an "extended" key (0x0001)
        Assert.Equal(0x0003u, WindowsInputs.KeyPress(Key.ArrowRight, false).Data.Keyboard.Flags);
    }

    // ----- Typing text -----

    [Fact]
    public void Text_SendsTheCharacterItself_ForAnyKeyboardLayout()
    {
        var events = WindowsInputs.Text("é");

        Assert.Equal(2, events.Length); // press + release
        Assert.All(events, e => Assert.Equal('é', e.Data.Keyboard.ScanCode));
        Assert.Equal(0x0004u, events[0].Data.Keyboard.Flags); // UNICODE
        Assert.Equal(0x0006u, events[1].Data.Keyboard.Flags); // UNICODE + KEYUP
    }

    [Fact]
    public void Text_NewLineAndTab_AreRealKeys()
    {
        var events = WindowsInputs.Text("\n\t");
        Assert.Equal([0x0D, 0x0D, 0x09, 0x09], events.Select(e => (int)e.Data.Keyboard.VirtualKey));
    }

    [Fact]
    public void Text_InvisibleCharacters_AreSkipped() =>
        Assert.Empty(WindowsInputs.Text("\0\r\u001b"));

    // ----- Volume -----

    [Theory]
    [InlineData(0.50f, 0.05f, 0.55f)]
    [InlineData(0.98f, 0.05f, 1f)]  // never above 100 %
    [InlineData(0.03f, -0.05f, 0f)] // never below 0 %
    public void VolumeSteps_StayBetween0And100(float level, float change, float expected) =>
        Assert.Equal(expected, WindowsAudioController.Change(level, change), precision: 4);

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(0.333f, 33)]
    [InlineData(1f, 100)]
    public void Volume_IsShownInPercent(float level, int percent) =>
        Assert.Equal(percent, WindowsAudioController.ToPercent(level));
}