using PurrNet;
using PurrNet.Transports;

namespace CapsuleGame
{
    /// <summary>Status lines shown in the HUD and in the session window, derived from the current connection state.</summary>
    public static class SessionStatusText
    {
        public static string ConnectionSummary(NetworkManager network, LabSessionBootstrap bootstrap, LocalLabAuthenticator auth, string bootstrapError)
        {
            if (!network) return "Disconnected";
            if (auth && auth.LastDenialKind.HasValue)
            {
                return "Connection denied | " + (auth.LastDenial?.ToString() ?? auth.LastDenialKind.ToString());
            }
            if (!string.IsNullOrEmpty(bootstrapError))
            {
                return bootstrap != null ? bootstrap.LastConnectionSummary : "Connection error";
            }

            SessionRuntimeConfig config = bootstrap ? bootstrap.RuntimeConfig : null;
            if (network.isServer)
            {
                int players = PlayerCount(network);
                int capacity = config != null ? config.MaxPlayers : ControllerContract.MaxPlayers;
                ushort port = PortOf(config);
                return config != null && config.AccessMode == SessionAccessMode.PrivateInternet
                    ? $"Host Online (PrivateInternet) | UDP {port} | {players}/{capacity} jogadores"
                    : $"Host (Lab Local) | {SessionDefaults.LoopbackAddress}:{port} | {players}/{capacity}";
            }
            if (network.isClient) return $"Client | Conectado ({RemoteOf(config)}:{PortOf(config)})";
            if (network.clientState == ConnectionState.Connecting) return $"Conectando em {RemoteOf(config)}:{PortOf(config)}...";
            return "Desconectado — clique em Sessão";
        }

        public static string Detailed(NetworkManager network, LabSessionBootstrap bootstrap)
        {
            if (!network) return "Sem NetworkManager na cena.";
            SessionRuntimeConfig config = bootstrap ? bootstrap.RuntimeConfig : null;
            if (network.isServer)
            {
                int players = PlayerCount(network);
                int capacity = config != null ? config.MaxPlayers : ControllerContract.MaxPlayers;
                string mode = config != null ? config.AccessMode.ToString() : nameof(SessionAccessMode.Loopback);
                string token = config != null && config.TokenConfigured ? "com token ativo" : "sem token";
                return $"Hospedando ({mode}) na porta UDP {PortOf(config)} | {players}/{capacity} jogador(es) | {token}.";
            }
            if (network.isClient) return $"Conectado a {RemoteOf(config)}:{PortOf(config)} (protocolo {ControllerContract.Protocol}).";
            if (network.clientState == ConnectionState.Connecting) return $"Tentando handshake UDP com {RemoteOf(config)}:{PortOf(config)}...";
            return "Desconectado — escolha Hospedar, Entrar ou Lab Local.";
        }

        static int PlayerCount(NetworkManager network) => network.players != null ? network.players.Count : 0;

        static ushort PortOf(SessionRuntimeConfig config) => config != null ? config.Port : SessionDefaults.Port;

        static string RemoteOf(SessionRuntimeConfig config) => config != null ? config.RemoteAddress : SessionDefaults.LoopbackAddress;
    }
}
