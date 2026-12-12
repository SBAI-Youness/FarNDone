using FarNDone.Core.Protocol;
using FarNDone.Server.Security;

namespace FarNDone.Server;

/// <summary>Where a phone is in the connection process.</summary>
public enum SessionState
{
    /// <summary>Just connected. Only "auth" and "ping" are allowed.</summary>
    NotAuthenticated,

    /// <summary>Right code sent; waiting for the owner to click Allow or Deny. Only "ping" is allowed.</summary>
    WaitingForApproval,

    /// <summary>Trusted: its commands control the PC.</summary>
    Authenticated,

    /// <summary>Disconnected. Nothing happens anymore.</summary>
    Closed,
}

/// <summary>
/// Everything the sessions share: there is one of each for the whole server.
/// </summary>
public sealed record ServerContext(
    PairingManager Pairing,
    DeviceRegistry Devices,
    CommandDispatcher Commands,
    IPairingApprover Approver,
    ConnectedPhones Phones,
    string PcName);

/// <summary>
/// One connected phone. It decides what the phone is allowed to do, depending on its state:
///
///   NotAuthenticated --(right code)--> WaitingForApproval --(Allow)--> Authenticated
///          |                                  |
///          +--(good token)--------------------|-------------------> Authenticated
///          |                                  |
///          +--(anything else)--> Closed <--(Deny)
///
/// Security rule: before Authenticated, any message other than "auth" or "ping" closes the connection.
/// </summary>
public sealed class PhoneSession
{
    /// <summary>
    /// A new connection has this long to send its code or token. Otherwise it is closed, so a stranger
    /// on the network cannot keep hundreds of connections open for free. The Android app sends its
    /// "auth" right after connecting, so 10 seconds is plenty.
    /// </summary>
    public static readonly TimeSpan LoginTimeout = TimeSpan.FromSeconds(10);

    private readonly IPhoneConnection _connection;
    private readonly ServerContext _context;

    // Messages arrive on the network thread, but Allow/Deny come from the window's thread.
    // The lock makes them take turns, so the state never changes twice at the same time.
    private readonly Lock _lock = new();

    // The buttons and keys this phone holds down, released if it leaves in the middle
    private readonly HeldInputs _held = new();

    public PhoneSession(IPhoneConnection connection, ServerContext context)
    {
        _connection = connection;
        _context = context;
    }

    public SessionState State { get; private set; } = SessionState.NotAuthenticated;

    /// <summary>The phone's name ("Pixel 7"), known once it sent a right code or a good token.</summary>
    public string? DeviceName { get; private set; }

    /// <summary>The trusted device this phone is, once authenticated. Null before.</summary>
    public TrustedDevice? Device { get; private set; }

    /// <summary>Called for every text message received from the phone.</summary>
    public void HandleMessage(string json)
    {
        lock (_lock)
        {
            ParseResult result = MessageParser.Parse(json);

            switch (State)
            {
                case SessionState.Authenticated:
                    // A trusted phone with a small bug should not be disconnected: we ignore bad messages
                    if (result.IsValid)
                    {
                        // Written down BEFORE running it: if the PC fails half-way,
                        // we still try to release the button when the phone leaves
                        _held.Track(result.Message);
                        SendIfNotNull(_context.Commands.Execute(result.Message));
                    }
                    break;

                case SessionState.NotAuthenticated:
                case SessionState.WaitingForApproval:
                    HandleBeforeAuthentication(result);
                    break;

                case SessionState.Closed:
                    break;
            }
        }
    }

    /// <summary>The owner clicked Allow: the phone becomes trusted and gets its token.</summary>
    public void Allow()
    {
        lock (_lock)
        {
            // The phone may have left while the question was on screen: then we trust nobody
            if (State != SessionState.WaitingForApproval)
            {
                return;
            }

            string token = _context.Devices.AddDevice(DeviceName!);
            Device = _context.Devices.FindByToken(token);
            State = SessionState.Authenticated;
            _connection.Send(ServerMessages.Paired(token, _context.PcName));
            _connection.Send(_context.Commands.CurrentState());
        }
    }

    /// <summary>The owner clicked Deny.</summary>
    public void Deny()
    {
        lock (_lock)
        {
            if (State == SessionState.WaitingForApproval)
            {
                Refuse(AuthFailReason.Denied);
            }
        }
    }

    /// <summary>Hangs up on this phone, for example when the owner removes it from the trusted devices.</summary>
    public void Disconnect()
    {
        lock (_lock)
        {
            if (State != SessionState.Closed)
            {
                Close();
            }
        }
    }

    /// <summary>The network says the phone is gone (the WebSocket connection calls this).</summary>
    public void ConnectionLost()
    {
        lock (_lock)
        {
            ReleaseHeldInputs();
            State = SessionState.Closed;
        }
    }

    /// <summary>
    /// Called by the server when <see cref="LoginTimeout"/> has passed since the phone connected.
    /// A phone that still has not sent its code or token is disconnected.
    /// A phone waiting for Allow is NOT: it did send the right code, and the owner may take a moment to click.
    /// </summary>
    public void LoginTimeUp()
    {
        lock (_lock)
        {
            if (State == SessionState.NotAuthenticated)
            {
                Close();
            }
        }
    }

    private void HandleBeforeAuthentication(ParseResult result)
    {
        if (!result.IsValid)
        {
            Close();
            return;
        }

        switch (result.Message)
        {
            case PingMessage ping:
                // Allowed: the phone can measure the delay even before pairing
                _connection.Send(ServerMessages.Pong(ping.Id));
                break;

            // "when ..." = this case only counts if the condition is true.
            // While waiting for Allow, a second "auth" falls to "default" and closes.
            case AuthWithCodeMessage auth when State == SessionState.NotAuthenticated:
                HandleCode(auth);
                break;

            case AuthWithTokenMessage auth when State == SessionState.NotAuthenticated:
                HandleToken(auth);
                break;

            default:
                // A command (move, key...) from an unknown phone: refused, connection closed
                Close();
                break;
        }
    }

    private void HandleCode(AuthWithCodeMessage auth)
    {
        switch (_context.Pairing.CheckCode(auth.Code))
        {
            case PairingCodeResult.Accepted:
                DeviceName = auth.Device;
                State = SessionState.WaitingForApproval;
                _connection.Send(ServerMessages.PairRequest());
                _context.Approver.AskOwner(this);
                break;
            case PairingCodeResult.BadCode:
                Refuse(AuthFailReason.BadCode);
                break;
            case PairingCodeResult.Expired:
                Refuse(AuthFailReason.Expired);
                break;
            case PairingCodeResult.TooManyAttempts:
                Refuse(AuthFailReason.TooManyAttempts);
                break;
        }
    }

    private void HandleToken(AuthWithTokenMessage auth)
    {
        TrustedDevice? device = _context.Devices.FindByToken(auth.Token);
        if (device == null)
        {
            Refuse(AuthFailReason.BadToken);
            return;
        }

        // We show the name saved at pairing, the one the owner approved
        DeviceName = device.Name;
        Device = device;
        State = SessionState.Authenticated;
        _connection.Send(ServerMessages.AuthOk(_context.PcName));
        _connection.Send(_context.Commands.CurrentState());
    }

    /// <summary>Tells the phone why it is refused, then hangs up.</summary>
    private void Refuse(AuthFailReason reason)
    {
        _connection.Send(ServerMessages.AuthFail(reason));
        Close();
    }

    private void Close()
    {
        ReleaseHeldInputs();
        State = SessionState.Closed;
        _connection.Close();
    }

    /// <summary>Releases every button and key this phone was still holding.</summary>
    private void ReleaseHeldInputs()
    {
        foreach (ClientMessage release in _held.TakeReleases())
        {
            try
            {
                _context.Commands.Execute(release);
            }
            catch (Exception error) when (error is IOException or ObjectDisposedException)
            {
                // The mouse device is broken or already removed (the app is closing):
                // there is nothing left to release, and the phone is leaving anyway
            }
        }
    }

    private void SendIfNotNull(string? json)
    {
        if (json != null)
        {
            _connection.Send(json);
        }
    }
}