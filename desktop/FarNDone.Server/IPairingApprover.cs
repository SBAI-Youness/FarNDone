namespace FarNDone.Server;

/// <summary>
/// Asks the PC owner "Allow this phone?". The PC window implements it.
/// </summary>
public interface IPairingApprover
{
    /// <summary>
    /// Shows the question for this phone and returns right away (never waits for the click).
    /// Later, the window calls <see cref="PhoneSession.Allow"/> or <see cref="PhoneSession.Deny"/>.
    /// </summary>
    void AskOwner(PhoneSession session);
}