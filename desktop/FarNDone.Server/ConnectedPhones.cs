using FarNDone.Server.Security;

namespace FarNDone.Server;

/// <summary>
/// The phones connected right now. The server adds a session when a phone connects
/// and removes it when it leaves. The PC window reads it to show "Connected"
/// and the pairing requests waiting for Allow / Deny.
/// </summary>
public sealed class ConnectedPhones
{
    private readonly Lock _lock = new();
    private readonly List<PhoneSession> _sessions = [];

    public void Add(PhoneSession session)
    {
        lock (_lock)
        {
            _sessions.Add(session);
        }
    }

    public void Remove(PhoneSession session)
    {
        lock (_lock)
        {
            _sessions.Remove(session);
        }
    }

    /// <summary>A copy of the list, safe to read from the window's thread.</summary>
    public IReadOnlyList<PhoneSession> All
    {
        get { lock (_lock) { return _sessions.ToList(); } }
    }

    /// <summary>Is this trusted device connected and authenticated right now?</summary>
    public bool IsConnected(TrustedDevice device) =>
        All.Any(session => session.State == SessionState.Authenticated && session.Device == device);

    /// <summary>Hangs up on every connection of this device (used when the owner removes it).</summary>
    public void Disconnect(TrustedDevice device)
    {
        foreach (PhoneSession session in All.Where(session => session.Device == device))
        {
            session.Disconnect();
        }
    }
}