using FarNDone.Core.Audio;
using FarNDone.Core.Input;
using FarNDone.Server;

namespace FarNDone.Tests;

// Pretend versions of the real things. They do nothing on the PC: they just write down
// what they were asked, so a test can check it. No mouse moves while the tests run.

/// <summary>Writes every call as a short line, like "move 12 -4" or "key ArrowRight down".</summary>
public sealed class FakeInputInjector : IInputInjector
{
    public List<string> Actions { get; } = [];

    /// <summary>When true, MoveMouse fails, like a real mouse device that cannot be written.</summary>
    public bool Broken { get; set; }

    public void MoveMouse(int dx, int dy)
    {
        if (Broken)
        {
            throw new IOException("mouse device not available");
        }
        Actions.Add($"move {dx} {dy}");
    }

    public void SetMouseButton(MouseButton button, bool down) => Actions.Add($"button {button} {UpDown(down)}");
    public void Scroll(int steps) => Actions.Add($"scroll {steps}");
    public void SetKey(Key key, bool down) => Actions.Add($"key {key} {UpDown(down)}");
    public void TypeText(string text) => Actions.Add($"text {text}");

    private static string UpDown(bool down) => down ? "down" : "up";
}

/// <summary>Writes "laser on" / "laser off" in the same list as the mouse, so tests see the order of everything.</summary>
public sealed class FakeLaserPointer(List<string> actions) : ILaserPointer
{
    public void Show() => actions.Add("laser on");
    public void Hide() => actions.Add("laser off");
}

/// <summary>A volume that lives in two variables.</summary>
public sealed class FakeAudioController : IAudioController
{
    public int Volume { get; set; } = 50;
    public bool Muted { get; set; }

    public void VolumeUp() => Volume = Math.Min(100, Volume + 5);
    public void VolumeDown() => Volume = Math.Max(0, Volume - 5);
    public void ToggleMute() => Muted = !Muted;
    public AudioState GetState() => new(Volume, Muted);
}

/// <summary>Keeps every message "sent" to the phone, and remembers if it was closed.</summary>
public sealed class FakePhoneConnection : IPhoneConnection
{
    public List<string> Sent { get; } = [];
    public bool Closed { get; private set; }

    public void Send(string json) => Sent.Add(json);
    public void Close() => Closed = true;
}

/// <summary>Remembers which phones were shown to the owner. The test clicks Allow/Deny itself.</summary>
public sealed class FakePairingApprover : IPairingApprover
{
    public List<PhoneSession> Asked { get; } = [];

    public void AskOwner(PhoneSession session) => Asked.Add(session);
}