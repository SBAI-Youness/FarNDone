using System.Net;
using System.Net.Sockets;

namespace FarNDone.Desktop.Services;

public static class NetworkAddress
{
    /// <summary>
    /// The PC's address on the local network (like 192.168.1.20), the one the phone must use.
    /// Returns null when the PC is not connected to a network.
    /// </summary>
    public static string? FindLocalIPv4()
    {
        try
        {
            // Trick: "connecting" a UDP socket sends NOTHING on the network.
            // It only asks the system which network card it would use to go outside,
            // and that card's address is the one the phone can reach.
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect(IPAddress.Parse("8.8.8.8"), 53);
            return (socket.LocalEndPoint as IPEndPoint)?.Address.ToString();
        }
        catch (SocketException)
        {
            return null;
        }
    }
}
