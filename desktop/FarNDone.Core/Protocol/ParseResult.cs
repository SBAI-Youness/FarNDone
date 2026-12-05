using System.Diagnostics.CodeAnalysis;

namespace FarNDone.Core.Protocol;

/// <summary>
/// What the parser gives back: either a valid message, or the reason it was refused.
/// Returning a result instead of throwing an exception means bad input can never crash the server.
/// </summary>
public sealed record ParseResult(ClientMessage? Message, string? Error)
{
    // This attribute tells the compiler: "when IsValid is true, Message is not null",
    // so the code that uses the result needs no extra null check.
    [MemberNotNullWhen(true, nameof(Message))]
    public bool IsValid => Message != null;

    public static ParseResult Ok(ClientMessage message) => new(message, null);

    public static ParseResult Fail(string error) => new(null, error);
}