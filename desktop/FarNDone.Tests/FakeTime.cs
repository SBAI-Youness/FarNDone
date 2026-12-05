namespace FarNDone.Tests;

/// <summary>
/// A clock we control. Instead of waiting 2 real minutes in a test,
/// we call Advance(TimeSpan.FromMinutes(2)) and the time "jumps".
/// </summary>
public sealed class FakeTime : TimeProvider
{
    private DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan duration) => _now += duration;
}
