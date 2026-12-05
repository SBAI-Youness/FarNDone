namespace FarNDone.Server;

/// <summary>
/// The link to ONE phone, seen from the session: "send this text", "hang up".
/// Step 4 implements it with a real WebSocket; the tests use a fake that just records.
/// </summary>
public interface IPhoneConnection
{
    /// <summary>Sends one JSON message to the phone. Must return quickly (no waiting for the network).</summary>
    void Send(string json);

    /// <summary>Closes the connection. The phone is disconnected.</summary>
    void Close();
}