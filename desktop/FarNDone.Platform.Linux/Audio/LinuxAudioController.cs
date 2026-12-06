using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using FarNDone.Core.Audio;

namespace FarNDone.Platform.Linux.Audio;

/// <summary>
/// The main volume on Linux, through "wpctl", the command-line tool of PipeWire
/// (the sound system of Fedora, Ubuntu and most current distributions).
///
/// Security: the program is started DIRECTLY, never through a shell, and every argument
/// is fixed in this file. Nothing coming from the phone is ever part of the command.
/// </summary>
public sealed class LinuxAudioController : IAudioController
{
    // "The current output", whatever it is (speakers, headphones, HDMI...)
    private const string DefaultOutput = "@DEFAULT_AUDIO_SINK@";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    // Returned when wpctl does not answer, so the phone still gets a state
    private AudioState _lastKnown = new(50, false);

    // "--limit 1.0": never above 100 %, which could damage speakers or ears
    public void VolumeUp() => RunWpctl("set-volume", "--limit", "1.0", DefaultOutput, "5%+");

    public void VolumeDown() => RunWpctl("set-volume", DefaultOutput, "5%-");

    public void ToggleMute() => RunWpctl("set-mute", DefaultOutput, "toggle");

    public AudioState GetState()
    {
        string? output = RunWpctl("get-volume", DefaultOutput);
        AudioState? state = output == null ? null : ParseVolume(output);
        if (state != null)
        {
            _lastKnown = state;
        }
        return _lastKnown;
    }

    /// <summary>Reads wpctl's answer: "Volume: 0.55" or "Volume: 0.55 [MUTED]".</summary>
    internal static AudioState? ParseVolume(string output)
    {
        string[] words = output.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        // InvariantCulture: "0.55" uses a dot, even on a PC set to French where decimals use a comma
        if (words.Length < 2 || words[0] != "Volume:"
            || !double.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double volume))
        {
            return null;
        }
        return new AudioState(Math.Clamp((int)Math.Round(volume * 100), 0, 100), output.Contains("[MUTED]"));
    }

    /// <summary>Runs wpctl with these arguments and returns what it printed, or null if it failed.</summary>
    private static string? RunWpctl(params string[] arguments)
    {
        var start = new ProcessStartInfo("wpctl")
        {
            UseShellExecute = false, // no shell: no way to inject a second command
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        // ArgumentList passes each argument separately: spaces or quotes cannot change their meaning
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using Process process = Process.Start(start)!;
            if (!process.WaitForExit(Timeout))
            {
                process.Kill();
                Console.Error.WriteLine("[audio] wpctl did not answer in time");
                return null;
            }
            return process.ExitCode == 0 ? process.StandardOutput.ReadToEnd() : null;
        }
        catch (Win32Exception)
        {
            // wpctl is not installed (a system without PipeWire)
            Console.Error.WriteLine("[audio] wpctl not found: volume control is not available");
            return null;
        }
    }
}
