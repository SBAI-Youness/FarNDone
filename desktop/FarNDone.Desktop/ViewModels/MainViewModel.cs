using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FarNDone.Desktop.Services;
using FarNDone.Server;
using FarNDone.Server.Security;

namespace FarNDone.Desktop.ViewModels;

/// <summary>One line of the "Trusted devices" list.</summary>
public sealed record DeviceRow(TrustedDevice Device, string Name, bool IsConnected)
{
    public string Status => IsConnected ? "Connected" : "Not connected";
}

/// <summary>
/// Everything the window shows, and what its buttons do.
/// The window (MainWindow.axaml) only displays these properties: it contains no logic.
///
/// Once per second it refreshes: the countdown, the code and QR code (a new code when it expires
/// or after it was used), the trusted devices, and the phone waiting for Allow / Deny.
/// </summary>
public partial class MainViewModel : ViewModelBase, IPairingApprover
{
    private readonly PairingManager _pairing;
    private readonly DeviceRegistry _devices;
    private readonly ConnectedPhones _phones;
    private readonly TimeProvider _time;
    private readonly DispatcherTimer _timer;

    public MainViewModel(PairingManager pairing, DeviceRegistry devices, ConnectedPhones phones,
                         TimeProvider time, string? address, int port)
    {
        _pairing = pairing;
        _devices = devices;
        _phones = phones;
        _time = time;
        Address = address ?? "No network";
        Port = port;

        // DispatcherTimer runs on the window's thread, so Refresh can change what is on screen
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Refresh();
    }

    // [ObservableProperty]: when the value changes, the window is told and redraws that part
    [ObservableProperty]
    public partial string ServerStatus { get; set; } = "Starting…";

    /// <summary>A problem to show in a yellow bar under the header (for example a missing permission), or null.</summary>
    [ObservableProperty]
    public partial string? Warning { get; set; }

    public string Address { get; }
    public int Port { get; }

    [ObservableProperty]
    public partial string Code { get; set; } = "";

    [ObservableProperty]
    public partial string ExpiresIn { get; set; } = "";

    [ObservableProperty]
    public partial Bitmap? QrCode { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<DeviceRow> Devices { get; set; } = [];

    /// <summary>The phone waiting for Allow / Deny, or null. The card is hidden when null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RequestQuestion))]
    public partial PhoneSession? Request { get; set; }

    public string RequestQuestion => $"Allow \"{Request?.DeviceName}\"?";

    /// <summary>
    /// Called by the server, on a network thread, when a phone sent the right code.
    /// We only ask the window's thread to refresh: the card with Allow / Deny appears.
    /// </summary>
    public void AskOwner(PhoneSession session) => Dispatcher.UIThread.Post(Refresh);

    // [RelayCommand] creates AllowCommand, DenyCommand and RemoveDeviceCommand for the buttons
    [RelayCommand]
    private void Allow()
    {
        Request?.Allow();
        Refresh();
    }

    [RelayCommand]
    private void Deny()
    {
        Request?.Deny();
        Refresh();
    }

    [RelayCommand]
    private void RemoveDevice(DeviceRow row)
    {
        // Forget its token, then hang up if it is connected right now
        _devices.Remove(row.Device);
        _phones.Disconnect(row.Device);
        Refresh();
    }

    private void Refresh()
    {
        RefreshCode();

        var rows = _devices.Devices
            .Select(device => new DeviceRow(device, device.Name, _phones.IsConnected(device)))
            .ToList();
        // Only replace the list when something changed, so the screen does not blink every second
        if (!rows.SequenceEqual(Devices))
        {
            Devices = rows;
        }

        // If the phone left while waiting, it is no longer WaitingForApproval and the card goes away
        Request = _phones.All.FirstOrDefault(session => session.State == SessionState.WaitingForApproval);
    }

    private void RefreshCode()
    {
        DateTimeOffset now = _time.GetUtcNow();
        if (now >= _pairing.ExpiresAt)
        {
            _pairing.NewCode();
        }

        // The code also changes after a phone used it, or after 5 wrong attempts
        string code = _pairing.CurrentCode;
        if (code != Code)
        {
            Code = code;
            // What the phone's scanner reads: everything it needs to connect (docs/PROTOCOL.md)
            QrCode = Address == "No network" ? null : QrCodeImage.Create($"farndone://{Address}:{Port}/{code}");
        }

        TimeSpan left = _pairing.ExpiresAt - now;
        ExpiresIn = left < TimeSpan.Zero ? "00:00" : left.ToString(@"mm\:ss");
    }
}
