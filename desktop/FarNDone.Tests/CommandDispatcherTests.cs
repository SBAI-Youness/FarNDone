using FarNDone.Core.Protocol;
using FarNDone.Server;

namespace FarNDone.Tests;

/// <summary>
/// Checks which actions each command produces on the (fake) mouse, keyboard and volume.
/// </summary>
public class CommandDispatcherTests
{
    private readonly FakeInputInjector _input = new();
    private readonly FakeAudioController _audio = new();
    private readonly CommandDispatcher _dispatcher;

    public CommandDispatcherTests()
    {
        _dispatcher = new CommandDispatcher(_input, _audio, new FakeLaserPointer(_input.Actions));
    }

    [Theory]
    [InlineData("""{"v":1,"t":"move","dx":12,"dy":-4}""", "move 12 -4")]
    [InlineData("""{"v":1,"t":"ptr","dx":3,"dy":-2}""", "move 3 -2")]
    [InlineData("""{"v":1,"t":"btn","btn":"left","down":true}""", "button Left down")]
    [InlineData("""{"v":1,"t":"btn","btn":"left","down":false}""", "button Left up")]
    [InlineData("""{"v":1,"t":"scroll","dy":-3}""", "scroll -3")]
    [InlineData("""{"v":1,"t":"key","code":"Escape","down":true}""", "key Escape down")]
    [InlineData("""{"v":1,"t":"text","s":"hello"}""", "text hello")]
    [InlineData("""{"v":1,"t":"laser","on":true}""", "laser on")]
    [InlineData("""{"v":1,"t":"laser","on":false}""", "laser off")]
    public void SimpleCommands_DoOneAction(string json, string expectedAction)
    {
        Assert.Null(Run(json));
        Assert.Equal([expectedAction], _input.Actions);
    }

    [Fact]
    public void Click_PressesAndReleases()
    {
        Run("""{"v":1,"t":"click","btn":"right","n":1}""");
        Assert.Equal(["button Right down", "button Right up"], _input.Actions);
    }

    [Fact]
    public void DoubleClick_DoesItTwice()
    {
        Run("""{"v":1,"t":"click","btn":"left","n":2}""");
        Assert.Equal(["button Left down", "button Left up", "button Left down", "button Left up"], _input.Actions);
    }

    [Theory]
    [InlineData("next", "ArrowRight")]
    [InlineData("prev", "ArrowLeft")]
    [InlineData("start", "F5")]
    [InlineData("end", "Escape")]
    [InlineData("black", "B")]
    public void Slide_PressesTheRightKey(string cmd, string key)
    {
        Assert.Null(Run($$"""{"v":1,"t":"slide","cmd":"{{cmd}}"}"""));
        Assert.Equal([$"key {key} down", $"key {key} up"], _input.Actions);
    }

    [Theory]
    [InlineData("playPause", "MediaPlayPause")]
    [InlineData("next", "MediaNext")]
    [InlineData("prev", "MediaPrevious")]
    public void MediaPlayback_PressesAMediaKey(string cmd, string key)
    {
        Assert.Null(Run($$"""{"v":1,"t":"media","cmd":"{{cmd}}"}"""));
        Assert.Equal([$"key {key} down", $"key {key} up"], _input.Actions);
    }

    [Fact]
    public void VolumeUp_ChangesTheVolume_AndSendsTheNewState()
    {
        string? reply = Run("""{"v":1,"t":"media","cmd":"volUp"}""");

        Assert.Equal(55, _audio.Volume);
        Assert.Equal("""{"v":1,"t":"state","volume":55,"muted":false}""", reply);
    }

    [Fact]
    public void VolumeDown_ChangesTheVolume_AndSendsTheNewState()
    {
        string? reply = Run("""{"v":1,"t":"media","cmd":"volDown"}""");

        Assert.Equal(45, _audio.Volume);
        Assert.Equal("""{"v":1,"t":"state","volume":45,"muted":false}""", reply);
    }

    [Fact]
    public void Mute_TogglesMute_AndSendsTheNewState()
    {
        string? reply = Run("""{"v":1,"t":"media","cmd":"mute"}""");

        Assert.True(_audio.Muted);
        Assert.Equal("""{"v":1,"t":"state","volume":50,"muted":true}""", reply);
    }

    [Fact]
    public void Ping_AnswersPong_WithTheSameId()
    {
        Assert.Equal("""{"v":1,"t":"pong","id":7}""", Run("""{"v":1,"t":"ping","id":7}"""));
        Assert.Empty(_input.Actions);
    }

    [Fact]
    public void Auth_DoesNothingHere()
    {
        // Authentication is the job of PhoneSession, not of the dispatcher
        Assert.Null(Run("""{"v":1,"t":"auth","code":"123456","device":"Pixel"}"""));
        Assert.Empty(_input.Actions);
    }

    private string? Run(string json)
    {
        ParseResult result = MessageParser.Parse(json);
        Assert.True(result.IsValid, result.Error);
        return _dispatcher.Execute(result.Message);
    }
}