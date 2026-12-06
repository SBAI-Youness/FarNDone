using FarNDone.Server.Security;

namespace FarNDone.Tests;

public class PairingManagerTests
{
    private readonly FakeTime _time = new();
    private readonly PairingManager _pairing;

    // xUnit creates a new object for EACH test, so every test starts with a fresh manager
    public PairingManagerTests()
    {
        _pairing = new PairingManager(_time);
    }

    [Fact]
    public void Code_IsSixDigits()
    {
        Assert.Matches("^[0-9]{6}$", _pairing.CurrentCode);
    }

    [Fact]
    public void Codes_AreRandom()
    {
        var codes = new HashSet<string>();
        for (int i = 0; i < 100; i++)
        {
            _pairing.NewCode();
            codes.Add(_pairing.CurrentCode);
        }
        // 100 random codes out of 1 000 000: almost all of them are different
        Assert.True(codes.Count > 90);
    }

    [Fact]
    public void RightCode_IsAccepted()
    {
        Assert.Equal(PairingCodeResult.Accepted, _pairing.CheckCode(_pairing.CurrentCode));
    }

    [Fact]
    public void WrongCode_IsRefused()
    {
        Assert.Equal(PairingCodeResult.BadCode, _pairing.CheckCode(OtherCode()));
    }

    [Fact]
    public void Code_WorksOnlyOnce()
    {
        string code = _pairing.CurrentCode;

        Assert.Equal(PairingCodeResult.Accepted, _pairing.CheckCode(code));
        Assert.NotEqual(PairingCodeResult.Accepted, _pairing.CheckCode(code));
    }

    [Fact]
    public void Code_StillWorksJustBefore2Minutes()
    {
        _time.Advance(TimeSpan.FromSeconds(119));
        Assert.Equal(PairingCodeResult.Accepted, _pairing.CheckCode(_pairing.CurrentCode));
    }

    [Fact]
    public void Code_ExpiresAfter2Minutes()
    {
        _time.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(PairingCodeResult.Expired, _pairing.CheckCode(_pairing.CurrentCode));
    }

    [Fact]
    public void NewCode_StartsANewCountdown()
    {
        _time.Advance(TimeSpan.FromMinutes(5));
        _pairing.NewCode();

        Assert.Equal(_time.GetUtcNow() + PairingManager.CodeLifetime, _pairing.ExpiresAt);
        Assert.Equal(PairingCodeResult.Accepted, _pairing.CheckCode(_pairing.CurrentCode));
    }

    [Fact]
    public void FourWrongAttempts_AreStillAllowed()
    {
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(PairingCodeResult.BadCode, _pairing.CheckCode(OtherCode()));
        }
        Assert.Equal(PairingCodeResult.Accepted, _pairing.CheckCode(_pairing.CurrentCode));
    }

    [Fact]
    public void FifthWrongAttempt_LocksPairing()
    {
        FailFourTimes();

        Assert.Equal(PairingCodeResult.TooManyAttempts, _pairing.CheckCode(OtherCode()));
    }

    [Fact]
    public void WhileLocked_EvenTheRightCodeIsRefused()
    {
        LockPairing();

        _time.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(PairingCodeResult.TooManyAttempts, _pairing.CheckCode(_pairing.CurrentCode));
    }

    [Fact]
    public void AfterOneMinute_PairingWorksAgain()
    {
        LockPairing();

        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(PairingCodeResult.Accepted, _pairing.CheckCode(_pairing.CurrentCode));
    }

    [Fact]
    public void AfterTheLock_TheCounterStartsAgainFromZero()
    {
        LockPairing();
        _time.Advance(TimeSpan.FromMinutes(1));

        // 4 new wrong attempts must not lock again: the old ones were forgotten
        FailFourTimes();
        Assert.Equal(PairingCodeResult.Accepted, _pairing.CheckCode(_pairing.CurrentCode));
    }

    [Fact]
    public void ASuccess_ResetsTheCounter()
    {
        FailFourTimes();
        _pairing.CheckCode(_pairing.CurrentCode); // success

        FailFourTimes();
        Assert.Equal(PairingCodeResult.Accepted, _pairing.CheckCode(_pairing.CurrentCode));
    }

    private void FailFourTimes()
    {
        for (int i = 0; i < 4; i++)
        {
            _pairing.CheckCode(OtherCode());
        }
    }

    private void LockPairing()
    {
        FailFourTimes();
        _pairing.CheckCode(OtherCode());
    }

    /// <summary>A 6-digit code that is surely not the current one.</summary>
    private string OtherCode() => _pairing.CurrentCode == "000000" ? "111111" : "000000";
}
