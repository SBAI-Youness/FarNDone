using System.Runtime.InteropServices;
using FarNDone.Core.Input;

namespace FarNDone.Platform.Windows.Input;

/// <summary>
/// The real mouse and keyboard on Windows, through SendInput. Unlike Linux there is no device
/// to create and no permission to ask.
///
/// Windows has one limit: a normal app cannot control a program running as administrator,
/// the "Do you want to allow this app..." screen, or the lock screen.
/// </summary>
public sealed class WindowsInputInjector : IInputInjector
{
    public void MoveMouse(int dx, int dy) => Send(WindowsInputs.Move(dx, dy));

    public void SetMouseButton(MouseButton button, bool down) => Send(WindowsInputs.Button(button, down));

    public void Scroll(int steps) => Send(WindowsInputs.Wheel(steps));

    public void SetKey(Key key, bool down) => Send(WindowsInputs.KeyPress(key, down));

    public void TypeText(string text) => Send(WindowsInputs.Text(text));

    // All the events go in ONE call: Windows guarantees nothing gets mixed in between them
    private static void Send(params SendInputApi.Input[] inputs)
    {
        if (inputs.Length == 0)
        {
            return;
        }

        uint accepted = SendInputApi.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<SendInputApi.Input>());
        if (accepted != inputs.Length)
        {
            // IOException, like the Linux version: the server writes it down and keeps the phone connected
            throw new IOException($"Windows blocked the mouse or keyboard (error {Marshal.GetLastPInvokeError()})");
        }
    }
}