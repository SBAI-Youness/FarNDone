using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using FarNDone.Core.Protocol;
using Microsoft.Extensions.Logging;

namespace FarNDone.Server;

/// <summary>
/// The real network link to ONE phone. It runs two loops at the same time:
/// - the receive loop reads messages one by one and gives them to the PhoneSession, in order
/// - the send loop takes the replies from a queue (the "outbox") and writes them to the phone
/// </summary>
internal sealed class WebSocketConnection : IPhoneConnection
{
    // A phone that never reads its replies is disconnected instead of filling the PC's memory
    private const int MaxWaitingReplies = 64;

    // After we say goodbye, the phone has 5 seconds to answer before we cut the line
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(5);

    private readonly WebSocket _socket;
    private readonly Channel<string> _outbox = Channel.CreateBounded<string>(MaxWaitingReplies);
    private readonly CancellationTokenSource _stop;

    public WebSocketConnection(WebSocket socket, CancellationToken serverStopping)
    {
        _socket = socket;
        // _stop is cancelled when the server stops, or when the phone takes too long to say goodbye
        _stop = CancellationTokenSource.CreateLinkedTokenSource(serverStopping);
    }

    /// <summary>Puts the message in the outbox and returns at once. The send loop does the writing.</summary>
    public void Send(string json)
    {
        if (!_outbox.Writer.TryWrite(json))
        {
            Close();
        }
    }

    /// <summary>
    /// Closes the outbox: the send loop first sends what is still waiting
    /// (like an "authFail"), then closes the connection.
    /// </summary>
    public void Close() => _outbox.Writer.TryComplete();

    /// <summary>Runs until the phone is gone. Never throws.</summary>
    public async Task RunAsync(PhoneSession session, ILogger logger)
    {
        Task sending = SendLoopAsync();
        try
        {
            await ReceiveLoopAsync(session, logger);
        }
        catch (WebSocketException)
        {
            // The phone disappeared without saying goodbye (Wi-Fi off, app killed): normal
        }
        catch (OperationCanceledException)
        {
            // The server is stopping, or the phone did not answer our goodbye
        }
        finally
        {
            session.ConnectionLost();
            Close();
            await sending;
            _stop.Dispose();
        }
    }

    private async Task ReceiveLoopAsync(PhoneSession session, ILogger logger)
    {
        // One buffer of exactly 4 KB: a bigger message simply does not fit
        byte[] buffer = new byte[ProtocolLimits.MaxMessageBytes];

        while (true)
        {
            // A WebSocket message can arrive in several pieces: we collect them until EndOfMessage
            int length = 0;
            ValueWebSocketReceiveResult piece;
            do
            {
                if (length == buffer.Length)
                {
                    logger.LogWarning("Message bigger than 4 KB: phone disconnected");
                    return;
                }
                piece = await _socket.ReceiveAsync(buffer.AsMemory(length), _stop.Token);
                length += piece.Count;
            }
            while (!piece.EndOfMessage);

            if (piece.MessageType == WebSocketMessageType.Close)
            {
                return; // the phone said goodbye
            }
            if (piece.MessageType == WebSocketMessageType.Binary)
            {
                logger.LogWarning("Binary message: the protocol only uses text. Phone disconnected");
                return;
            }

            string json = Encoding.UTF8.GetString(buffer, 0, length);
            try
            {
                // We wait for this message to be fully handled before reading the next one,
                // so "down" can never be handled after "up"
                session.HandleMessage(json);
            }
            catch (Exception error)
            {
                // A problem on the PC side (for example the mouse device cannot be written)
                // must not kill the connection: we write it down and keep going
                logger.LogError(error, "Could not handle a message");
            }
        }
    }

    private async Task SendLoopAsync()
    {
        try
        {
            // Waits for messages in the outbox, until Close() closes it
            await foreach (string json in _outbox.Reader.ReadAllAsync(_stop.Token))
            {
                await _socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, endOfMessage: true, _stop.Token);
            }

            // Everything is sent: we say goodbye...
            if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", _stop.Token);
            }
            // ...and if the phone does not answer in time, the receive loop is stopped
            _stop.CancelAfter(CloseTimeout);
        }
        catch (WebSocketException)
        {
        }
        catch (OperationCanceledException)
        {
        }
    }
}