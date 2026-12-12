using FarNDone.Core.Audio;
using FarNDone.Core.Input;
using FarNDone.Core.Protocol;

namespace FarNDone.Server;

/// <summary>
/// Turns a checked message from an AUTHENTICATED phone into actions on the PC.
/// It does not know about Linux or Windows: it only calls the Core interfaces.
/// </summary>
public sealed class CommandDispatcher
{
    private readonly IInputInjector _input;
    private readonly IAudioController _audio;
    private readonly ILaserPointer _laser;

    public CommandDispatcher(IInputInjector input, IAudioController audio, ILaserPointer laser)
    {
        _input = input;
        _audio = audio;
        _laser = laser;
    }

    /// <summary>Runs the message. Returns a JSON reply for the phone, or null when there is nothing to answer.</summary>
    public string? Execute(ClientMessage message)
    {
        switch (message)
        {
            case MoveMessage move:
                _input.MoveMouse(move.Dx, move.Dy);
                return null;

            case PointerMessage pointer:
                // The laser pointer moves the cursor, like the trackpad, but from the gyroscope
                _input.MoveMouse(pointer.Dx, pointer.Dy);
                return null;

            case LaserMessage laser:
                if (laser.On)
                {
                    _laser.Show();
                }
                else
                {
                    _laser.Hide();
                }
                return null;

            case ClickMessage click:
                // A click is "press then release"; a double click is that twice
                for (int i = 0; i < click.Count; i++)
                {
                    _input.SetMouseButton(click.Button, true);
                    _input.SetMouseButton(click.Button, false);
                }
                return null;

            case ButtonMessage button:
                _input.SetMouseButton(button.Button, button.Down);
                return null;

            case ScrollMessage scroll:
                _input.Scroll(scroll.Dy);
                return null;

            case KeyMessage key:
                _input.SetKey(key.Key, key.Down);
                return null;

            case TextMessage text:
                _input.TypeText(text.Text);
                return null;

            case SlideMessage slide:
                PressKey(SlideKey(slide.Command));
                return null;

            case MediaMessage media:
                return ExecuteMedia(media.Command);

            case PingMessage ping:
                return ServerMessages.Pong(ping.Id);

            default:
                // "auth" messages are handled by PhoneSession, never here
                return null;
        }
    }

    /// <summary>The "state" message (volume and mute), sent right after a phone connects.</summary>
    public string CurrentState() => ServerMessages.State(_audio.GetState());

    // Presentation programs (PowerPoint, LibreOffice, Google Slides, PDF viewers)
    // all understand these keys, so we do not need a special API for each program
    private static Key SlideKey(SlideCommand command) => command switch
    {
        SlideCommand.Next => Key.ArrowRight,
        SlideCommand.Previous => Key.ArrowLeft,
        SlideCommand.Start => Key.F5,
        SlideCommand.End => Key.Escape,
        SlideCommand.Black => Key.B,
        _ => throw new ArgumentOutOfRangeException(nameof(command)),
    };

    private string? ExecuteMedia(MediaCommand command)
    {
        switch (command)
        {
            // Volume changes: we answer with the new state, so the phone's slider follows
            case MediaCommand.VolumeUp:
                _audio.VolumeUp();
                return CurrentState();
            case MediaCommand.VolumeDown:
                _audio.VolumeDown();
                return CurrentState();
            case MediaCommand.Mute:
                _audio.ToggleMute();
                return CurrentState();

            // Play/pause, next, previous: the media keys of a keyboard, understood by
            // Spotify, VLC, YouTube in the browser...
            case MediaCommand.PlayPause:
                PressKey(Key.MediaPlayPause);
                return null;
            case MediaCommand.Next:
                PressKey(Key.MediaNext);
                return null;
            case MediaCommand.Previous:
                PressKey(Key.MediaPrevious);
                return null;
            default:
                return null;
        }
    }

    private void PressKey(Key key)
    {
        _input.SetKey(key, true);
        _input.SetKey(key, false);
    }
}