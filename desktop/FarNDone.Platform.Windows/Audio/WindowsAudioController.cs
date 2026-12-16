using System.Runtime.InteropServices;
using FarNDone.Core.Audio;
using NAudio.CoreAudioApi;

namespace FarNDone.Platform.Windows.Audio;

/// <summary>
/// The main volume on Windows, through Core Audio (the same volume as the taskbar icon).
/// NAudio gives us the Core Audio functions as normal C# classes.
/// </summary>
public sealed class WindowsAudioController : IAudioController
{
    private const float Step = 0.05f; // 5 %, like on Linux

    // Returned when there is no sound output, so the phone still gets a state
    private AudioState _lastKnown = new(50, false);

    public void VolumeUp() => WithVolume(volume => volume.MasterVolumeLevelScalar = Change(volume.MasterVolumeLevelScalar, Step));

    public void VolumeDown() => WithVolume(volume => volume.MasterVolumeLevelScalar = Change(volume.MasterVolumeLevelScalar, -Step));

    public void ToggleMute() => WithVolume(volume => volume.Mute = !volume.Mute);

    public AudioState GetState()
    {
        WithVolume(volume => _lastKnown = new AudioState(ToPercent(volume.MasterVolumeLevelScalar), volume.Mute));
        return _lastKnown;
    }

    /// <summary>The new level, from 0 (silent) to 1 (100 %). Rounded, so 5 % steps stay exact.</summary>
    internal static float Change(float level, float change) => Math.Clamp(MathF.Round(level + change, 2), 0f, 1f);

    internal static int ToPercent(float level) => Math.Clamp((int)MathF.Round(level * 100), 0, 100);

    /// <summary>
    /// Opens the current output (speakers, headphones...), uses its volume, and closes it.
    /// We ask for it every time: the user may plug headphones in while the app runs.
    /// </summary>
    private static void WithVolume(Action<AudioEndpointVolume> action)
    {
        try
        {
            using var devices = new MMDeviceEnumerator();
            using MMDevice output = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            action(output.AudioEndpointVolume);
        }
        catch (COMException error)
        {
            // Usually: this PC has no sound output right now. The mouse and keyboard still work.
            Console.Error.WriteLine($"[audio] volume not available: {error.Message}");
        }
    }
}