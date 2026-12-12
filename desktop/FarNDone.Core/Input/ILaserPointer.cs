namespace FarNDone.Core.Input;

/// <summary>
/// The red dot shown on the PC while the phone's laser pointer button is held.
/// The dot follows the cursor; the gyroscope moves the cursor with "ptr" messages, as before.
/// Each system draws it its own way (FarNDone.Platform.*).
/// </summary>
public interface ILaserPointer
{
    /// <summary>Shows the red dot instead of the normal cursor.</summary>
    void Show();

    /// <summary>Back to the normal cursor.</summary>
    void Hide();
}