using System.Net;
using System.Net.Sockets;

namespace CapsuleGame
{
    /// <summary>Checks synchronously whether this machine can bind a UDP port before a server starts.</summary>
    public static class UdpPortProbe
    {
        public static bool TryCheckAvailable(ushort port, out string error)
        {
            error = string.Empty;
            try
            {
                // Explicit socket: on Linux/Mono a UdpClient may bind with SO_REUSEADDR and
                // would not collide with a busy port, so reuse is disabled before binding.
                using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    probe.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, false);
                    probe.Bind(new IPEndPoint(IPAddress.Any, port));
                    return true;
                }
            }
            catch (SocketException ex)
            {
                error = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? $"Porta UDP {port} ja esta em uso por outro processo. Escolha outra porta (ex.: 5001) ou feche o servidor anterior."
                    : $"Nao foi possivel abrir a porta UDP {port} ({ex.SocketErrorCode}): {ex.Message}";
                return false;
            }
        }
    }
}
