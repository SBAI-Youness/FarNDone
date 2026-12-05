using System.Text.Json;
using FarNDone.Core.Audio;

namespace FarNDone.Core.Protocol;

/// <summary>
/// Builds the JSON messages the PC sends to the phone (section 5 of docs/PROTOCOL.md).
/// One method per message, so the server never writes JSON by hand.
/// </summary>
public static class ServerMessages
{
    public static string PairRequest() =>
        ToJson(new { v = ProtocolLimits.Version, t = "pairRequest" });

    public static string Paired(string token, string pcName) =>
        ToJson(new { v = ProtocolLimits.Version, t = "paired", token, pc = pcName });

    public static string AuthOk(string pcName) =>
        ToJson(new { v = ProtocolLimits.Version, t = "authOk", pc = pcName });

    public static string AuthFail(AuthFailReason reason) =>
        ToJson(new { v = ProtocolLimits.Version, t = "authFail", reason = ReasonName(reason) });

    public static string Pong(int id) =>
        ToJson(new { v = ProtocolLimits.Version, t = "pong", id });

    public static string State(AudioState state) =>
        // Clamp: whatever the audio code returns, the phone always gets 0 to 100
        ToJson(new { v = ProtocolLimits.Version, t = "state", volume = Math.Clamp(state.Volume, 0, 100), muted = state.Muted });

    // An anonymous object "new { v = 1, t = ... }" becomes {"v":1,"t":...},
    // with the fields in the order we wrote them
    private static string ToJson(object message) => JsonSerializer.Serialize(message);

    private static string ReasonName(AuthFailReason reason) => reason switch
    {
        AuthFailReason.BadCode => "badCode",
        AuthFailReason.Expired => "expired",
        AuthFailReason.Denied => "denied",
        AuthFailReason.BadToken => "badToken",
        AuthFailReason.TooManyAttempts => "tooManyAttempts",
        _ => throw new ArgumentOutOfRangeException(nameof(reason)),
    };
}