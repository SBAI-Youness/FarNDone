using System.Net;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FarNDone.Core.Audio;
using FarNDone.Core.Input;
using FarNDone.Desktop.Services;
using FarNDone.Desktop.ViewModels;
using FarNDone.Desktop.Views;
using FarNDone.Platform.Linux.Audio;
using FarNDone.Platform.Linux.Input;
using FarNDone.Platform.Linux.Pointer;
using FarNDone.Platform.Windows.Audio;
using FarNDone.Platform.Windows.Input;
using FarNDone.Platform.Windows.Pointer;
using FarNDone.Server;
using FarNDone.Server.Security;

namespace FarNDone.Desktop;

/// <summary>
/// The start of the app. This is the ONE place where every piece is created and connected
/// (pairing, trusted devices, mouse, volume, server, window).
/// </summary>
public partial class App : Application
{
    private FarNDoneServer? _server;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            TimeProvider time = TimeProvider.System;
            var pairing = new PairingManager(time);
            var devices = new DeviceRegistry(TrustedDevicesFile(), time);
            var phones = new ConnectedPhones();
            var (input, audio, platformWarning) = CreatePlatform();
            ILaserPointer laser = CreateLaserPointer();

            var viewModel = new MainViewModel(pairing, devices, phones, time,
                                              NetworkAddress.FindLocalIPv4(), FarNDoneServer.DefaultPort);

            // The ViewModel is also the "approver": it shows the Allow / Deny card
            var context = new ServerContext(pairing, devices, new CommandDispatcher(input, audio, laser),
                                            viewModel, phones, Environment.MachineName);

            // IPAddress.Any: phones on the Wi-Fi network can connect, not only this PC
            _server = new FarNDoneServer(context, IPAddress.Any, FarNDoneServer.DefaultPort);
            viewModel.ServerStatus = StartServer(_server);
            viewModel.Warning = platformWarning;

            desktop.MainWindow = new MainWindow { DataContext = viewModel };

            // Closing the window stops the server and disconnects the phones.
            // Task.Run: the stopping happens on another thread, so it can never wait for the
            // window's thread (which is busy closing). 5 seconds at most, then the app closes anyway.
            desktop.Exit += (_, _) =>
            {
                Task.Run(() => _server.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(5));
                // Removes the virtual mouse/keyboard from the system, and the red dot
                (input as IDisposable)?.Dispose();
                (laser as IDisposable)?.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Chooses the mouse/keyboard and volume code for this system.
    /// This is the ONLY place in the whole app that checks which system it runs on.
    /// Returns a warning for the window when the real control is not available.
    /// </summary>
    private static (IInputInjector, IAudioController, string?) CreatePlatform()
    {
        if (OperatingSystem.IsLinux())
        {
            var audio = new LinuxAudioController();
            try
            {
                return (new LinuxInputInjector(), audio, null);
            }
            catch (Exception error) when (error is UnauthorizedAccessException or IOException)
            {
                // Usually the /dev/uinput permission. The app still opens, pairs phones and controls
                // the volume; the window says what to fix for the mouse and keyboard.
                return (new LoggingInputInjector(), audio, error.Message);
            }
        }

        if (OperatingSystem.IsWindows())
        {
            return (new WindowsInputInjector(), new WindowsAudioController(), null);
        }

        return (new LoggingInputInjector(), new LoggingAudioController(),
                "This system is not supported: mouse, keyboard and volume control are disabled.");
    }

    /// <summary>
    /// The red laser dot. On Windows it is a small window; on Linux it is drawn with X11. Wayland desktops do not let an app
    /// draw above the others or hide the cursor, so there the gyroscope only moves the normal cursor.
    /// </summary>
    private static ILaserPointer CreateLaserPointer()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return new WindowsLaserPointer();
            }
            if (OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") != "wayland")
            {
                return new X11LaserPointer();
            }
        }
        catch (Exception error) when (error is InvalidOperationException or DllNotFoundException)
        {
            Console.WriteLine($"[laser] red dot not available: {error.Message}");
        }
        return new LoggingLaserPointer();
    }

    private static string StartServer(FarNDoneServer server)
    {
        try
        {
            // Starting takes a few milliseconds: waiting here is simpler than async code at startup
            server.StartAsync().GetAwaiter().GetResult();
            return $"Server running · port {FarNDoneServer.DefaultPort}";
        }
        catch (IOException)
        {
            // Usually: another FarNDone is already open
            return $"Server stopped · port {FarNDoneServer.DefaultPort} is already in use";
        }
    }

    /// <summary>
    /// ~/.config/FarNDone/trusted_devices.json on Linux,
    /// %AppData%\FarNDone\trusted_devices.json on Windows.
    /// ApplicationData gives the right folder on each system, without checking which system it is.
    /// </summary>
    private static string TrustedDevicesFile() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FarNDone", "trusted_devices.json");
}