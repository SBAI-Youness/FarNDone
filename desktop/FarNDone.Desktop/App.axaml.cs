using System.Net;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FarNDone.Core.Audio;
using FarNDone.Core.Input;
using FarNDone.Desktop.Services;
using FarNDone.Desktop.ViewModels;
using FarNDone.Desktop.Views;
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
            var (input, audio) = CreatePlatform();

            var viewModel = new MainViewModel(pairing, devices, phones, time,
                                              NetworkAddress.FindLocalIPv4(), FarNDoneServer.DefaultPort);

            // The ViewModel is also the "approver": it shows the Allow / Deny card
            var context = new ServerContext(pairing, devices, new CommandDispatcher(input, audio),
                                            viewModel, phones, Environment.MachineName);

            // IPAddress.Any: phones on the Wi-Fi network can connect, not only this PC
            _server = new FarNDoneServer(context, IPAddress.Any, FarNDoneServer.DefaultPort);
            viewModel.ServerStatus = StartServer(_server);

            desktop.MainWindow = new MainWindow { DataContext = viewModel };

            // Closing the window stops the server and disconnects the phones.
            // Task.Run: the stopping happens on another thread, so it can never wait for the
            // window's thread (which is busy closing). 5 seconds at most, then the app closes anyway.
            desktop.Exit += (_, _) => Task.Run(() => _server.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(5));
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Chooses the mouse/keyboard and volume code for this system.
    /// The Linux and Windows versions are not written yet: every system uses the
    /// console-only versions for now, so the rest of the app can already be tried.
    /// </summary>
    private static (IInputInjector, IAudioController) CreatePlatform()
    {
        return (new LoggingInputInjector(), new LoggingAudioController());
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
