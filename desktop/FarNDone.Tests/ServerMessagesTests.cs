using FarNDone.Core.Audio;
using FarNDone.Core.Protocol;

namespace FarNDone.Tests;

/// <summary>
/// The phone expects these exact JSON texts (section 5 of docs/PROTOCOL.md).
/// </summary>
public class ServerMessagesTests
{
    [Fact]
    public void PairRequest() =>
        Assert.Equal("""{"v":1,"t":"pairRequest"}""", ServerMessages.PairRequest());

    [Fact]
    public void Paired() =>
        Assert.Equal("""{"v":1,"t":"paired","token":"abc","pc":"Fedora"}""", ServerMessages.Paired("abc", "Fedora"));

    [Fact]
    public void AuthOk() =>
        Assert.Equal("""{"v":1,"t":"authOk","pc":"Fedora"}""", ServerMessages.AuthOk("Fedora"));

    [Theory]
    [InlineData(AuthFailReason.BadCode, "badCode")]
    [InlineData(AuthFailReason.Expired, "expired")]
    [InlineData(AuthFailReason.Denied, "denied")]
    [InlineData(AuthFailReason.BadToken, "badToken")]
    [InlineData(AuthFailReason.TooManyAttempts, "tooManyAttempts")]
    public void AuthFail(AuthFailReason reason, string expected) =>
        Assert.Equal($$"""{"v":1,"t":"authFail","reason":"{{expected}}"}""", ServerMessages.AuthFail(reason));

    [Fact]
    public void Pong() =>
        Assert.Equal("""{"v":1,"t":"pong","id":42}""", ServerMessages.Pong(42));

    [Fact]
    public void State() =>
        Assert.Equal("""{"v":1,"t":"state","volume":60,"muted":false}""", ServerMessages.State(new AudioState(60, false)));

    [Fact]
    public void State_VolumeIsAlwaysBetween0And100() =>
        Assert.Equal("""{"v":1,"t":"state","volume":100,"muted":true}""", ServerMessages.State(new AudioState(150, true)));

    [Fact]
    public void ServerMessages_CanBeReadBack()
    {
        // What the PC writes is valid JSON with "v":1, the same format the phone uses
        using var document = System.Text.Json.JsonDocument.Parse(ServerMessages.Pong(7));
        Assert.Equal(1, document.RootElement.GetProperty("v").GetInt32());
    }
}