using System.Text.Json;
using FarNDone.Core.Protocol;
using FarNDone.Server;
using FarNDone.Server.Security;

namespace FarNDone.Tests;

/// <summary>
/// The whole connection story of a phone, without any network:
/// we play the phone (HandleMessage) and the PC owner (Allow / Deny) ourselves.
/// </summary>
public class PhoneSessionTests : IDisposable
{
    private const string Move = """{"v":1,"t":"move","dx":5,"dy":5}""";

    private readonly string _folder = Directory.CreateTempSubdirectory("farndone-tests-").FullName;
    private readonly FakeTime _time = new();
    private readonly FakeInputInjector _input = new();
    private readonly FakeAudioController _audio = new();
    private readonly FakePairingApprover _approver = new();
    private readonly PairingManager _pairing;
    private readonly DeviceRegistry _devices;
    private readonly ServerContext _context;

    public PhoneSessionTests()
    {
        _pairing = new PairingManager(_time);
        _devices = new DeviceRegistry(Path.Combine(_folder, "trusted_devices.json"), _time);
        _context = new ServerContext(_pairing, _devices, new CommandDispatcher(_input, _audio, new FakeLaserPointer(_input.Actions)), _approver, new ConnectedPhones(), "Fedora");
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    // ----- Before authentication: the door is closed -----

    [Fact]
    public void CommandBeforeAuth_ClosesTheConnection_AndDoesNothing()
    {
        var (session, phone) = Connect();

        session.HandleMessage(Move);

        Assert.True(phone.Closed);
        Assert.Equal(SessionState.Closed, session.State);
        Assert.Empty(_input.Actions); // the mouse did NOT move
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"v":1,"t":"shutdown"}""")]
    [InlineData("""{"v":1,"t":"key","code":"Enter","down":true}""")]
    public void AnythingElseBeforeAuth_ClosesTheConnection(string json)
    {
        var (session, phone) = Connect();

        session.HandleMessage(json);

        Assert.True(phone.Closed);
        Assert.Empty(_input.Actions);
    }

    [Fact]
    public void PingBeforeAuth_IsAnswered()
    {
        var (session, phone) = Connect();

        session.HandleMessage("""{"v":1,"t":"ping","id":3}""");

        Assert.Equal(["""{"v":1,"t":"pong","id":3}"""], phone.Sent);
        Assert.False(phone.Closed);
    }

    [Fact]
    public void AfterClosing_NothingIsProcessed()
    {
        var (session, phone) = Connect();
        session.HandleMessage(Move);   // closes
        phone.Sent.Clear();

        session.HandleMessage(SendCode(_pairing.CurrentCode));

        Assert.Empty(phone.Sent);
        Assert.Empty(_approver.Asked);
    }

    // ----- First pairing with the 6-digit code -----

    [Fact]
    public void WrongCode_IsRefused()
    {
        var (session, phone) = Connect();

        session.HandleMessage(SendCode(WrongCode()));

        Assert.Equal([ServerMessages.AuthFail(AuthFailReason.BadCode)], phone.Sent);
        Assert.True(phone.Closed);
        Assert.Empty(_approver.Asked);
    }

    [Fact]
    public void ExpiredCode_IsRefused()
    {
        var (session, phone) = Connect();
        _time.Advance(TimeSpan.FromMinutes(3));

        session.HandleMessage(SendCode(_pairing.CurrentCode));

        Assert.Equal([ServerMessages.AuthFail(AuthFailReason.Expired)], phone.Sent);
        Assert.True(phone.Closed);
    }

    [Fact]
    public void AfterFiveWrongCodes_TheRightCodeIsRefusedToo()
    {
        for (int i = 0; i < 5; i++)
        {
            Connect().Session.HandleMessage(SendCode(WrongCode()));
        }
        var (session, phone) = Connect();

        session.HandleMessage(SendCode(_pairing.CurrentCode));

        Assert.Equal([ServerMessages.AuthFail(AuthFailReason.TooManyAttempts)], phone.Sent);
    }

    [Fact]
    public void RightCode_AsksTheOwner()
    {
        var (session, phone) = Connect();

        session.HandleMessage(SendCode(_pairing.CurrentCode));

        Assert.Equal([ServerMessages.PairRequest()], phone.Sent);
        Assert.Equal(SessionState.WaitingForApproval, session.State);
        Assert.Equal("Pixel 7", session.DeviceName);
        Assert.Same(session, Assert.Single(_approver.Asked));
        Assert.False(phone.Closed);
    }

    [Fact]
    public void WhileWaitingForAllow_CommandsAreStillRefused()
    {
        var (session, phone) = WaitForApproval();

        session.HandleMessage(Move);

        Assert.True(phone.Closed);
        Assert.Empty(_input.Actions);
    }

    [Fact]
    public void WhileWaitingForAllow_ASecondAuthCloses()
    {
        var (session, phone) = WaitForApproval();
        _pairing.NewCode();

        session.HandleMessage(SendCode(_pairing.CurrentCode));

        Assert.True(phone.Closed);
    }

    [Fact]
    public void Allow_SendsATokenAndTheVolume()
    {
        var (session, phone) = WaitForApproval();

        session.Allow();

        Assert.Equal(SessionState.Authenticated, session.State);
        Assert.Equal(3, phone.Sent.Count); // pairRequest, paired, state
        Assert.Equal("paired", Field(phone.Sent[1], "t"));
        Assert.Equal("Fedora", Field(phone.Sent[1], "pc"));
        Assert.Equal(ServerMessages.State(new(50, false)), phone.Sent[2]);
        Assert.Equal("Pixel 7", Assert.Single(_devices.Devices).Name);
    }

    [Fact]
    public void AfterAllow_CommandsControlThePC()
    {
        var (session, _) = WaitForApproval();
        session.Allow();

        session.HandleMessage(Move);

        Assert.Equal(["move 5 5"], _input.Actions);
    }

    [Fact]
    public void Deny_RefusesThePhone_AndTrustsNobody()
    {
        var (session, phone) = WaitForApproval();

        session.Deny();

        Assert.Equal(ServerMessages.AuthFail(AuthFailReason.Denied), phone.Sent[^1]); // ^1 = the last one
        Assert.True(phone.Closed);
        Assert.Empty(_devices.Devices);
    }

    [Fact]
    public void Allow_AfterThePhoneLeft_TrustsNobody()
    {
        var (session, phone) = WaitForApproval();
        session.ConnectionLost();

        session.Allow();

        Assert.Empty(_devices.Devices);
        Assert.Single(phone.Sent); // only the pairRequest, no token
    }

    [Fact]
    public void ClickingAllowTwice_TrustsThePhoneOnce()
    {
        var (session, _) = WaitForApproval();

        session.Allow();
        session.Allow();

        Assert.Single(_devices.Devices);
    }

    [Fact]
    public void Code_CannotBeUsedByTwoPhones()
    {
        string code = _pairing.CurrentCode;
        Connect().Session.HandleMessage(SendCode(code)); // the first phone uses the code
        var (second, secondPhone) = Connect();

        second.HandleMessage(SendCode(code));             // a second phone tries the same code

        Assert.Equal([ServerMessages.AuthFail(AuthFailReason.BadCode)], secondPhone.Sent);
        Assert.Single(_approver.Asked);
    }

    // ----- Reconnection with the token -----

    [Fact]
    public void Token_ReconnectsWithoutAskingAgain()
    {
        string token = PairAPhone();
        var (session, phone) = Connect();

        session.HandleMessage(SendToken(token));

        Assert.Equal(SessionState.Authenticated, session.State);
        Assert.Equal([ServerMessages.AuthOk("Fedora"), ServerMessages.State(new(50, false))], phone.Sent);
        Assert.Single(_approver.Asked); // only the first pairing asked the owner
        Assert.Equal("Pixel 7", session.DeviceName);
    }

    [Fact]
    public void UnknownToken_IsRefused()
    {
        var (session, phone) = Connect();

        session.HandleMessage(SendToken(new string('a', 64)));

        Assert.Equal([ServerMessages.AuthFail(AuthFailReason.BadToken)], phone.Sent);
        Assert.True(phone.Closed);
    }

    [Fact]
    public void RemovedPhone_CannotReconnect()
    {
        string token = PairAPhone();
        _devices.Remove(_devices.FindByToken(token)!);
        var (session, phone) = Connect();

        session.HandleMessage(SendToken(token));

        Assert.Equal([ServerMessages.AuthFail(AuthFailReason.BadToken)], phone.Sent);
    }

    [Fact]
    public void Device_IsKnownAfterAllow()
    {
        var (session, _) = WaitForApproval();
        Assert.Null(session.Device);

        session.Allow();

        Assert.Equal(Assert.Single(_devices.Devices), session.Device);
    }

    [Fact]
    public void Device_IsKnownAfterToken()
    {
        string token = PairAPhone();
        var (session, _) = Connect();

        session.HandleMessage(SendToken(token));

        Assert.Equal(_devices.FindByToken(token), session.Device);
    }

    [Fact]
    public void Disconnect_HangsUp()
    {
        var (session, phone) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));

        session.Disconnect();

        Assert.True(phone.Closed);
        Assert.Equal(SessionState.Closed, session.State);
    }

    // ----- Once authenticated -----

    [Fact]
    public void BadMessage_FromATrustedPhone_IsIgnored_NotClosed()
    {
        var (session, phone) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));

        session.HandleMessage("""{"v":1,"t":"move","dx":99999,"dy":0}""");
        session.HandleMessage(Move);

        Assert.False(phone.Closed);
        Assert.Equal(["move 5 5"], _input.Actions);
    }

    [Fact]
    public void VolumeCommand_RepliesWithTheNewState()
    {
        var (session, phone) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));

        session.HandleMessage("""{"v":1,"t":"media","cmd":"volUp"}""");

        Assert.Equal(ServerMessages.State(new(55, false)), phone.Sent[^1]);
    }

    // ----- Login time limit -----

    [Fact]
    public void LoginTimeUp_ClosesAPhoneThatDidNotLogIn()
    {
        var (session, phone) = Connect();
        session.HandleMessage("""{"v":1,"t":"ping","id":1}"""); // a ping does not give more time

        session.LoginTimeUp();

        Assert.True(phone.Closed);
        Assert.Equal(SessionState.Closed, session.State);
    }

    [Fact]
    public void LoginTimeUp_DoesNotCloseATrustedPhone()
    {
        var (session, phone) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));

        session.LoginTimeUp();

        Assert.False(phone.Closed);
        Assert.Equal(SessionState.Authenticated, session.State);
    }

    [Fact]
    public void LoginTimeUp_DoesNotCloseAPhoneWaitingForAllow()
    {
        // The right code was sent: the owner may take more than 10 seconds to click Allow
        var (session, phone) = WaitForApproval();

        session.LoginTimeUp();

        Assert.False(phone.Closed);
        Assert.Equal(SessionState.WaitingForApproval, session.State);
    }

    // ----- Buttons and keys held when the phone leaves -----

    [Fact]
    public void PhoneLost_ReleasesTheButtonsAndKeysItHeld()
    {
        var (session, _) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));
        session.HandleMessage("""{"v":1,"t":"btn","btn":"left","down":true}""");   // a drag started...
        session.HandleMessage("""{"v":1,"t":"key","code":"ArrowRight","down":true}""");

        session.ConnectionLost();                                                // ...and the Wi-Fi was lost

        Assert.Equal(["button Left down", "key ArrowRight down", "button Left up", "key ArrowRight up"], _input.Actions);
    }

    [Fact]
    public void PhoneLost_DoesNotReleaseWhatWasAlreadyReleased()
    {
        var (session, _) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));
        session.HandleMessage("""{"v":1,"t":"btn","btn":"left","down":true}""");
        session.HandleMessage("""{"v":1,"t":"btn","btn":"left","down":false}""");

        session.ConnectionLost();

        Assert.Equal(["button Left down", "button Left up"], _input.Actions);
    }

    [Fact]
    public void RemovedPhone_ReleasesTheButtonsItHeld()
    {
        var (session, phone) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));
        session.HandleMessage("""{"v":1,"t":"btn","btn":"right","down":true}""");

        session.Disconnect(); // the owner clicked Remove in the PC window

        Assert.True(phone.Closed);
        Assert.Equal(["button Right down", "button Right up"], _input.Actions);
    }

    [Fact]
    public void PhoneLost_WithTheLaserOn_HidesTheRedDot()
    {
        var (session, _) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));
        session.HandleMessage("""{"v":1,"t":"laser","on":true}""");

        session.ConnectionLost(); // the phone left while the pointer button was held

        Assert.Equal(["laser on", "laser off"], _input.Actions);
    }

    [Fact]
    public void LaserAlreadyOff_IsNotHiddenAgain()
    {
        var (session, _) = Connect();
        session.HandleMessage(SendToken(PairAPhone()));
        session.HandleMessage("""{"v":1,"t":"laser","on":true}""");
        session.HandleMessage("""{"v":1,"t":"laser","on":false}""");

        session.ConnectionLost();

        Assert.Equal(["laser on", "laser off"], _input.Actions);
    }

    // ----- Helpers -----

    private (PhoneSession Session, FakePhoneConnection Phone) Connect()
    {
        var phone = new FakePhoneConnection();
        return (new PhoneSession(phone, _context), phone);
    }

    private (PhoneSession Session, FakePhoneConnection Phone) WaitForApproval()
    {
        var (session, phone) = Connect();
        session.HandleMessage(SendCode(_pairing.CurrentCode));
        return (session, phone);
    }

    /// <summary>Pairs "Pixel 7" with the code + Allow, and returns the token the phone received.</summary>
    private string PairAPhone()
    {
        var (session, phone) = WaitForApproval();
        session.Allow();
        return Field(phone.Sent[1], "token");
    }

    private static string SendCode(string code) => $$"""{"v":1,"t":"auth","code":"{{code}}","device":"Pixel 7"}""";

    private static string SendToken(string token) => $$"""{"v":1,"t":"auth","token":"{{token}}","device":"Pixel 7"}""";

    private string WrongCode() => _pairing.CurrentCode == "000000" ? "111111" : "000000";

    private static string Field(string json, string name)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty(name).GetString()!;
    }
}
