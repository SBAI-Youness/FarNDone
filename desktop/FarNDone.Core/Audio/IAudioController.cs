namespace FarNDone.Core.Audio;

/// <summary>
/// Something that can change the PC's main volume.
/// Linux (wpctl) and Windows (NAudio) each write their own version.
/// </summary>
public interface IAudioController
{
    void VolumeUp();
    void VolumeDown();
    void ToggleMute();

    /// <summary>The current volume, sent to the phone in a "state" message.</summary>
    AudioState GetState();
}

/// <summary>Volume from 0 to 100, and whether the sound is muted.</summary>
public sealed record AudioState(int Volume, bool Muted);