namespace FarNDone.Core.Protocol;

/// <summary>The "cmd" of a "media" message.</summary>
public enum MediaCommand
{
    VolumeUp,
    VolumeDown,
    Mute,
    PlayPause,
    Next,
    Previous,
}

/// <summary>The "cmd" of a "slide" message.</summary>
public enum SlideCommand
{
    Next,
    Previous,
    Start,
    End,
    Black,
}

/// <summary>The "reason" of an "authFail" message sent to the phone.</summary>
public enum AuthFailReason
{
    BadCode,
    Expired,
    Denied,
    BadToken,
    TooManyAttempts,
}