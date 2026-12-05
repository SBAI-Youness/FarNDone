using System.Security.Cryptography;

namespace FarNDone.Server.Security;

/// <summary>What happened when a phone tried a pairing code.</summary>
public enum PairingCodeResult
{
    Accepted,
    BadCode,
    Expired,
    TooManyAttempts,
}

/// <summary>
/// The 6-digit pairing code shown on the PC.
/// Rules (docs/PROTOCOL.md section 7):
/// - random, and usable only once
/// - expires after 2 minutes
/// - after 5 wrong attempts, pairing is locked for 1 minute
/// </summary>
public sealed class PairingManager
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(1);
    public const int MaxWrongAttempts = 5;

    // We ask this object for the time instead of using DateTimeOffset.UtcNow directly:
    // the tests can give a fake clock and "jump" 2 minutes ahead without waiting
    private readonly TimeProvider _time;

    // Several phones can try a code at the same moment (one thread each).
    // The lock makes them take turns, so the counter and the code stay correct.
    private readonly Lock _lock = new();

    private string _code = "";
    private DateTimeOffset _expiresAt;
    private int _wrongAttempts;
    private DateTimeOffset _lockedUntil = DateTimeOffset.MinValue;

    public PairingManager(TimeProvider time)
    {
        _time = time;
        CreateCode();
    }

    /// <summary>The code to show on the PC screen (and in the QR code).</summary>
    public string CurrentCode
    {
        get { lock (_lock) { return _code; } }
    }

    /// <summary>When the current code stops working, for the countdown on screen.</summary>
    public DateTimeOffset ExpiresAt
    {
        get { lock (_lock) { return _expiresAt; } }
    }

    /// <summary>Throws away the current code and makes a new one (for example when it expires).</summary>
    public void NewCode()
    {
        lock (_lock)
        {
            CreateCode();
        }
    }

    /// <summary>Checks a code sent by a phone.</summary>
    public PairingCodeResult CheckCode(string code)
    {
        lock (_lock)
        {
            DateTimeOffset now = _time.GetUtcNow();

            // While locked, even the right code is refused: guessing is useless
            if (now < _lockedUntil)
            {
                return PairingCodeResult.TooManyAttempts;
            }

            if (now >= _expiresAt)
            {
                return PairingCodeResult.Expired;
            }

            if (code == _code)
            {
                // Single use: a second phone cannot reuse the same code
                _wrongAttempts = 0;
                CreateCode();
                return PairingCodeResult.Accepted;
            }

            _wrongAttempts++;
            if (_wrongAttempts >= MaxWrongAttempts)
            {
                _wrongAttempts = 0;
                _lockedUntil = now + LockDuration;
                // The attacker's guesses were about the old code: they are now worthless
                CreateCode();
                return PairingCodeResult.TooManyAttempts;
            }
            return PairingCodeResult.BadCode;
        }
    }

    // Always called inside the lock
    private void CreateCode()
    {
        // RandomNumberGenerator is the cryptographic random generator: impossible to predict.
        // (System.Random is NOT safe here: its numbers can be guessed.)
        // "D6" writes the number with 6 digits, adding zeros in front: 42 -> "000042"
        _code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        _expiresAt = _time.GetUtcNow() + CodeLifetime;
    }
}