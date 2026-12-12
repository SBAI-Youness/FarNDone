using FarNDone.Core.Input;
using FarNDone.Core.Protocol;

namespace FarNDone.Server;

/// <summary>
/// Remembers which mouse buttons and keys ONE phone is holding down right now, and whether
/// its laser pointer is on. If the phone disappears in the middle of a drag (Wi-Fi lost, app killed),
/// we release them. Otherwise the PC would keep the button pressed (or the red dot on screen)
/// until someone notices.
/// </summary>
internal sealed class HeldInputs
{
    private readonly HashSet<MouseButton> _buttons = [];
    private readonly HashSet<Key> _keys = [];
    private bool _laserOn;

    /// <summary>Called for every command of the phone. Only "btn", "key" and "laser" change something.</summary>
    public void Track(ClientMessage message)
    {
        switch (message)
        {
            case ButtonMessage button when button.Down:
                _buttons.Add(button.Button);
                break;
            case ButtonMessage button:
                _buttons.Remove(button.Button);
                break;
            case KeyMessage key when key.Down:
                _keys.Add(key.Key);
                break;
            case KeyMessage key:
                _keys.Remove(key.Key);
                break;
            case LaserMessage laser:
                _laserOn = laser.On;
                break;
        }
    }

    /// <summary>
    /// The "release" messages for everything still held, then forgets them.
    /// They are normal messages, so they go through the same CommandDispatcher as the phone's.
    /// </summary>
    public List<ClientMessage> TakeReleases()
    {
        var releases = new List<ClientMessage>();
        foreach (MouseButton button in _buttons)
        {
            releases.Add(new ButtonMessage(button, Down: false));
        }
        foreach (Key key in _keys)
        {
            releases.Add(new KeyMessage(key, Down: false));
        }

        if (_laserOn)
        {
            releases.Add(new LaserMessage(On: false));
        }

        _buttons.Clear();
        _keys.Clear();
        _laserOn = false;
        return releases;
    }
}