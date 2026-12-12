using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using FarNDone.Core.Protocol;
using FarNDone.Server;
using FarNDone.Server.Security;

namespace FarNDone.Tests;

/// <summary>
/// The whole server for real: Kestrel, WebSockets, JSON over the network.
/// Only the mouse, keyboard and volume are fakes. The test plays the phone
/// with ClientWebSocket (the WebSocket client built into .NET).
///
/// IAsyncLifetime: xUnit calls InitializeAsync before each test (start the server)
/// and DisposeAsync after it (stop the server, delete the temporary folder).
/// </summary>
public class ServerEndToEndTests : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly string _folder = Directory.CreateTempSubdirectory("farndone-tests-").FullName;
    private readonly FakeTime _time = new();
    private readonly FakeInputInjector _input = new();
    private readonly FakeAudioController _audio = new();
    private readonly FakePairingApprover _approver = new();
    private readonly ConnectedPhones _phones = new();
    private readonly PairingManager _pairing;
    private readonly DeviceRegistry _devices;
    private readonly ServerContext _context;
    private readonly FarNDoneServer _server;

    public ServerEndToEndTests()
    {
        _pairing = new PairingManager(_time);
        _devices = new DeviceRegistry(Path.Combine(_folder, "trusted_devices.json"), _time);
        _context = new ServerContext(_pairing, _devices, new CommandDispatcher(_input, _audio, new FakeLaserPointer(_input.Actions)), _approver, _phones, "Fedora");
        // Port 0: the system picks a free port, so tests never fight over 8765
        _server = new FarNDoneServer(_context, IPAddress.Loopback, 0);
    }

    public Task InitializeAsync() => _server.StartAsync();

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
        Directory.Delete(_folder, recursive: true);
    }

    // ----- The full story, over the network -----

    [Fact]
    public async Task Pairing_ThenControl_ThenReconnect()
    {
        // 1. The phone connects and sends the code shown on the PC
        using var phone = await ConnectAsync();
        await SendAsync(phone, Auth("code", _pairing.CurrentCode));
        Assert.Equal(ServerMessages.PairRequest(), await ReceiveAsync(phone));

        // 2. The owner clicks Allow on the PC
        await WaitUntilAsync(() => _approver.Asked.Count == 1);
        _approver.Asked[0].Allow();

        string paired = await ReceiveAsync(phone);
        Assert.Equal("paired", Field(paired, "t"));
        Assert.Equal(ServerMessages.State(new(50, false)), await ReceiveAsync(phone));

        // 3. The phone moves the mouse. The ping is answered only after the move is done,
        //    because messages are handled one at a time, in order.
        await SendAsync(phone, """{"v":1,"t":"move","dx":12,"dy":-4}""");
        await PingAsync(phone, 1);
        Assert.Equal(["move 12 -4"], _input.Actions);

        // 4. The phone closes the app, comes back later with its token: no question asked
        await phone.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        using var phoneAgain = await ConnectAsync();
        await SendAsync(phoneAgain, Auth("token", Field(paired, "token")));
        Assert.Equal(ServerMessages.AuthOk("Fedora"), await ReceiveAsync(phoneAgain));
        Assert.Single(_approver.Asked);
    }

    [Fact]
    public async Task Messages_AreHandledInTheOrderTheyWereSent()
    {
        using var phone = await ConnectTrustedPhoneAsync();

        for (int i = 1; i <= 100; i++)
        {
            await SendAsync(phone, $$"""{"v":1,"t":"move","dx":{{i}},"dy":0}""");
        }
        await PingAsync(phone, 1);

        Assert.Equal(Enumerable.Range(1, 100).Select(i => $"move {i} 0"), _input.Actions);
    }

    [Fact]
    public async Task PingBeforeAuth_IsAnswered()
    {
        using var phone = await ConnectAsync();
        await PingAsync(phone, 42);
    }

    // ----- Security over the network -----

    [Fact]
    public async Task CommandBeforeAuth_ClosesTheConnection()
    {
        using var phone = await ConnectAsync();

        await SendAsync(phone, """{"v":1,"t":"move","dx":5,"dy":5}""");

        await AssertClosedByServerAsync(phone);
        Assert.Empty(_input.Actions);
    }

    [Fact]
    public async Task WrongCode_GetsAReason_ThenTheConnectionCloses()
    {
        using var phone = await ConnectAsync();
        string wrongCode = _pairing.CurrentCode == "000000" ? "111111" : "000000";

        await SendAsync(phone, Auth("code", wrongCode));

        // The reason arrives BEFORE the goodbye: the outbox is emptied before closing
        Assert.Equal(ServerMessages.AuthFail(AuthFailReason.BadCode), await ReceiveAsync(phone));
        await AssertClosedByServerAsync(phone);
    }

    [Fact]
    public async Task MessageBiggerThan4KB_ClosesTheConnection()
    {
        using var phone = await ConnectAsync();

        await SendAsync(phone, new string('x', ProtocolLimits.MaxMessageBytes + 1));

        await AssertClosedByServerAsync(phone);
    }

    [Fact]
    public async Task MessageOfExactly4KB_IsAccepted()
    {
        using var phone = await ConnectAsync();
        // A valid ping, padded with spaces up to exactly 4096 bytes
        string ping = """{"v":1,"t":"ping","id":9}""";
        await SendAsync(phone, ping + new string(' ', ProtocolLimits.MaxMessageBytes - ping.Length));

        Assert.Equal(ServerMessages.Pong(9), await ReceiveAsync(phone));
    }

    [Fact]
    public async Task BinaryMessage_ClosesTheConnection()
    {
        using var phone = await ConnectAsync();

        await phone.SendAsync(new byte[] { 1, 2, 3 }, WebSocketMessageType.Binary, true, CancellationToken.None);

        await AssertClosedByServerAsync(phone);
    }

    [Fact]
    public async Task WebBrowser_IsRefused()
    {
        // A web page would send its address in the "Origin" header
        using var browser = new ClientWebSocket();
        browser.Options.SetRequestHeader("Origin", "http://some-website.example");

        await Assert.ThrowsAsync<WebSocketException>(() =>
            browser.ConnectAsync(new Uri($"ws://127.0.0.1:{_server.Port}/ws"), CancellationToken.None));
    }

    [Fact]
    public async Task OtherAddresses_AreRefused()
    {
        using var client = new ClientWebSocket();

        await Assert.ThrowsAsync<WebSocketException>(() =>
            client.ConnectAsync(new Uri($"ws://127.0.0.1:{_server.Port}/admin"), CancellationToken.None));
    }

    [Fact]
    public async Task PhoneLeavesBeforeAllow_AllowTrustsNobody()
    {
        using var phone = await ConnectAsync();
        await SendAsync(phone, Auth("code", _pairing.CurrentCode));
        await ReceiveAsync(phone); // pairRequest
        await WaitUntilAsync(() => _approver.Asked.Count == 1);
        PhoneSession session = _approver.Asked[0];

        await phone.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        await WaitUntilAsync(() => session.State == SessionState.Closed);
        session.Allow();

        Assert.Empty(_devices.Devices);
    }

    [Fact]
    public async Task RemovingADevice_DisconnectsIt_AndItsTokenStopsWorking()
    {
        using var phone = await ConnectTrustedPhoneAsync();
        TrustedDevice device = Assert.Single(_devices.Devices);

        // What the Remove button in the PC window does
        _devices.Remove(device);
        _phones.Disconnect(device);

        await AssertClosedByServerAsync(phone);
        Assert.Empty(_devices.Devices);
    }

    [Fact]
    public async Task SilentConnection_IsClosedAfterTheLoginTime()
    {
        // A second server with a short login time, so the test does not wait 10 seconds
        await using var server = new FarNDoneServer(_context, IPAddress.Loopback, 0, TimeSpan.FromMilliseconds(200));
        await server.StartAsync();
        using var stranger = new ClientWebSocket();
        await stranger.ConnectAsync(new Uri($"ws://127.0.0.1:{server.Port}/ws"), CancellationToken.None);

        // It sends nothing at all...
        await AssertClosedByServerAsync(stranger);
    }

    [Fact]
    public async Task PhoneLostDuringADrag_TheButtonIsReleased()
    {
        using var phone = await ConnectTrustedPhoneAsync();
        await SendAsync(phone, """{"v":1,"t":"btn","btn":"left","down":true}""");
        await PingAsync(phone, 1); // the press is done on the PC

        phone.Abort(); // the phone vanishes without saying goodbye, like when the Wi-Fi is lost

        await WaitUntilAsync(() => _input.Actions.Contains("button Left up"));
    }

    // ----- The list of connected phones -----

    [Fact]
    public async Task ConnectedPhones_FollowsThePhone()
    {
        Assert.Empty(_phones.All);

        using var phone = await ConnectTrustedPhoneAsync();
        TrustedDevice device = Assert.Single(_devices.Devices);
        Assert.True(_phones.IsConnected(device));

        await phone.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        await WaitUntilAsync(() => _phones.All.Count == 0);
        Assert.False(_phones.IsConnected(device));
    }

    [Fact]
    public async Task PhoneWaitingForAllow_IsNotConnectedYet()
    {
        using var phone = await ConnectAsync();
        await SendAsync(phone, Auth("code", _pairing.CurrentCode));
        await ReceiveAsync(phone); // pairRequest

        PhoneSession session = Assert.Single(_phones.All);
        Assert.Equal(SessionState.WaitingForApproval, session.State);
        Assert.Null(session.Device);
    }

    // ----- Robustness -----

    [Fact]
    public async Task ErrorOnThePC_DoesNotDisconnectThePhone()
    {
        using var phone = await ConnectTrustedPhoneAsync();
        _input.Broken = true;

        await SendAsync(phone, """{"v":1,"t":"move","dx":1,"dy":1}""");

        // Still connected and answering
        await PingAsync(phone, 5);
    }

    [Fact]
    public async Task SeveralPhones_AtTheSameTime()
    {
        using var first = await ConnectTrustedPhoneAsync();
        using var second = await ConnectTrustedPhoneAsync();

        await PingAsync(first, 1);
        await PingAsync(second, 2);
    }

    // ----- Helpers: what the Android app will do -----

    private async Task<ClientWebSocket> ConnectAsync()
    {
        var phone = new ClientWebSocket();
        await phone.ConnectAsync(new Uri($"ws://127.0.0.1:{_server.Port}/ws"), CancellationToken.None);
        return phone;
    }

    /// <summary>A phone that is already paired (token saved directly in the registry).</summary>
    private async Task<ClientWebSocket> ConnectTrustedPhoneAsync()
    {
        string token = _devices.AddDevice("Pixel 7");
        var phone = await ConnectAsync();
        await SendAsync(phone, Auth("token", token));
        Assert.Equal(ServerMessages.AuthOk("Fedora"), await ReceiveAsync(phone));
        await ReceiveAsync(phone); // state
        return phone;
    }

    private static Task SendAsync(ClientWebSocket phone, string json) =>
        phone.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None);

    private static async Task<string> ReceiveAsync(ClientWebSocket phone)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var buffer = new byte[ProtocolLimits.MaxMessageBytes];
        WebSocketReceiveResult result = await phone.ReceiveAsync(buffer, timeout.Token);
        Assert.Equal(WebSocketMessageType.Text, result.MessageType);
        return Encoding.UTF8.GetString(buffer, 0, result.Count);
    }

    private static async Task PingAsync(ClientWebSocket phone, int id)
    {
        await SendAsync(phone, $$"""{"v":1,"t":"ping","id":{{id}}}""");
        Assert.Equal(ServerMessages.Pong(id), await ReceiveAsync(phone));
    }

    private static async Task AssertClosedByServerAsync(ClientWebSocket phone)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var buffer = new byte[ProtocolLimits.MaxMessageBytes];
        try
        {
            WebSocketReceiveResult result = await phone.ReceiveAsync(buffer, timeout.Token);
            Assert.Equal(WebSocketMessageType.Close, result.MessageType);
        }
        catch (WebSocketException)
        {
            // The server cut the line without the polite goodbye: also closed
        }
    }

    /// <summary>Some things happen on the server's threads: we check every 10 ms, for 5 s at most.</summary>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Waited too long");
            await Task.Delay(10);
        }
    }

    private static string Auth(string field, string value) =>
        $$"""{"v":1,"t":"auth","{{field}}":"{{value}}","device":"Pixel 7"}""";

    private static string Field(string json, string name)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty(name).GetString()!;
    }
}
