using System.Globalization;
using PurrNet.Authentication;

namespace CapsuleGame
{
    /// <summary>Texts shown to players and written to server logs (never contains the session token).</summary>
    public static class SessionMessages
    {
        public static string DescribeDenial(LabDenial? denial, DenialKind kind)
        {
            if (denial.HasValue)
            {
                switch (denial.Value)
                {
                    case LabDenial.Protocol:
                        return $"Versao de protocolo incompativel (esperado protocolo {ControllerContract.Protocol}, release {ControllerContract.Release}). Atualize cliente e servidor para a mesma versao.";
                    case LabDenial.Configuration:
                    case LabDenial.Content:
                        return "Build ou configuracao de jogo incompativel com o servidor.";
                    case LabDenial.LocalOnly:
                        return "Servidor esta aceitando apenas conexoes locais (127.0.0.1). Peca ao host para ativar PrivateInternet ('Permitir Internet').";
                    case LabDenial.InvalidToken:
                        return "Token / senha incorreta ou ausente para esta sessao privada.";
                    case LabDenial.ServerFull:
                        return "Sessao lotada: o limite de jogadores configurado no servidor foi atingido.";
                }
            }
            return $"Conexao recusada pelo servidor ({kind}).";
        }

        public static string ServerBanner(SessionRuntimeConfig config)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "[CapsuleServer] Ready | version={0} | protocol={1} | mode={2} | listen={3}:{4} | maxPlayers={5} | session=\"{6}\" | tokenConfigured={7} | " +
                    "source={8}",
                ControllerContract.Release,
                ControllerContract.Protocol,
                config.AccessMode,
                config.BindAddress,
                config.Port,
                config.MaxPlayers,
                config.SessionName,
                config.TokenConfigured,
                config.ConfigSource);
        }

        public static string ConnectTimeout(SessionRuntimeConfig config)
        {
            return $"Tempo esgotado tentando conectar em {config.RemoteAddress}:{config.Port} via UDP. Confira IP/DNS/VPN, firewall (UDP {config.Port}), port forwarding ou CGNAT.";
        }

        public static string ConnectionLost(SessionRuntimeConfig config)
        {
            return $"Conexao perdida com {config.RemoteAddress}:{config.Port}. Verifique sua rede ou clique em Reconectar.";
        }

        public static string ConnectFailed(SessionRuntimeConfig config)
        {
            return $"Nao foi possivel conectar em {config.RemoteAddress}:{config.Port} (timeout UDP). Confira IP/VPN, firewall (UDP {config.Port}), port forwarding ou CGNAT.";
        }

        public static string PortInUseOnThisDevice(ushort port)
        {
            return $"Porta UDP {port} ja esta em uso neste dispositivo. Escolha outra porta.";
        }
    }
}
