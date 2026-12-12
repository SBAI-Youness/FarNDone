using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FarNDone.Server;

/// <summary>
/// The WebSocket server the phones connect to: ws://&lt;pc-ip&gt;:8765/ws
/// It uses Kestrel, the web server built into .NET, with raw WebSockets (no SignalR).
/// For each phone that connects, it creates a PhoneSession and lets it decide everything.
/// </summary>
public sealed class FarNDoneServer : IAsyncDisposable
{
    public const int DefaultPort = 8765;

    private readonly WebApplication _app;
    private readonly ServerContext _context;
    private readonly TimeSpan _loginTimeout;

    /// <param name="address">IPAddress.Any to accept phones on the network, IPAddress.Loopback for tests.</param>
    /// <param name="port">8765 normally; 0 lets the system pick a free port (useful for tests).</param>
    /// <param name="loginTimeout">Normally <see cref="PhoneSession.LoginTimeout"/>; shorter in tests, so they do not wait 10 s.</param>
    public FarNDoneServer(ServerContext context, IPAddress address, int port, TimeSpan? loginTimeout = null)
    {
        _context = context;
        _loginTimeout = loginTimeout ?? PhoneSession.LoginTimeout;

        // "Slim" = only the basics: no MVC, no Razor pages, nothing we do not use
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(address, port));
        // Our own messages ("Phone connected") are kept; ASP.NET's internal details are hidden
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        // By default ASP.NET catches the system's "stop" signals (Ctrl+C, SIGTERM) for itself,
        // which made the app impossible to stop from outside. The app that hosts the server
        // decides when it ends, so the server leaves these signals alone.
        builder.Services.AddSingleton<IHostLifetime, NoSignalsLifetime>();

        _app = builder.Build();
        _app.UseWebSockets(new WebSocketOptions
        {
            // Every 15 s the PC checks the phone is still there; no answer after 15 more s = gone.
            // Without this, a phone that lost Wi-Fi would look connected forever.
            KeepAliveInterval = TimeSpan.FromSeconds(15),
            KeepAliveTimeout = TimeSpan.FromSeconds(15),
        });
        _app.Run(HandleRequestAsync);
    }

    /// <summary>The real port, useful when 0 was asked. Read it after StartAsync.</summary>
    public int Port => new Uri(_app.Urls.First()).Port;

    public Task StartAsync() => _app.StartAsync();

    /// <summary>Stops the server and disconnects every phone.</summary>
    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private async Task HandleRequestAsync(HttpContext http)
    {
        if (http.Request.Path != "/ws")
        {
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        if (!http.WebSockets.IsWebSocketRequest)
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        // Web browsers always send an "Origin" header; the Android app does not.
        // Refusing it stops a web page opened on this network from talking to the PC.
        if (http.Request.Headers.Origin.Count > 0)
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        using var socket = await http.WebSockets.AcceptWebSocketAsync();
        string address = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        _app.Logger.LogInformation("Phone connected from {Address}", address);

        var connection = new WebSocketConnection(socket, _app.Lifetime.ApplicationStopping);
        var session = new PhoneSession(connection, _context);
        _context.Phones.Add(session);

        // After the login time, a phone that did not send its code or token is closed.
        // "using": when the phone leaves earlier, the timer is cancelled.
        using var loginTimer = new Timer(_ => session.LoginTimeUp(), null, _loginTimeout, Timeout.InfiniteTimeSpan);
        try
        {
            await connection.RunAsync(session, _app.Logger);
        }
        finally
        {
            _context.Phones.Remove(session);
        }

        _app.Logger.LogInformation("Phone {Device} disconnected ({Address})", session.DeviceName ?? "(not paired)", address);
    }

    /// <summary>A "lifetime" that does nothing: no signal handling, no console messages.</summary>
    private sealed class NoSignalsLifetime : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}