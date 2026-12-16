using FarNDone.Core.Audio;

namespace FarNDone.Desktop.Services;

/// <summary>
/// A volume that lives in memory and is written to the console.
/// Used on systems that are not supported (neither Linux nor Windows).
/// </summary>
public sealed class LoggingAudioController : IAudioController
{
    private int _volume = 50;
    private bool _muted;

    public void VolumeUp() => Log(_volume = Math.Min(100, _volume + 5));
    public void VolumeDown() => Log(_volume = Math.Max(0, _volume - 5));

    public void ToggleMute()
    {
        _muted = !_muted;
        Log(_volume);
    }

    public AudioState GetState() => new(_volume, _muted);

    private void Log(int volume) => Console.WriteLine($"[audio] volume {volume}{(_muted ? " (muted)" : "")}");
}