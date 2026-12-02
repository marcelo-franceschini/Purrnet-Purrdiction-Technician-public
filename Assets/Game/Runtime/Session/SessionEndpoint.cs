using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace CapsuleGame
{
    /// <summary>Parsing and resolution of the address a player types to join a session.</summary>
    public static class SessionEndpoint
    {
        public static bool IsLoopbackAddress(IPAddress address)
        {
            return address != null && IPAddress.IsLoopback(Unmap(address));
        }

        public static bool IsLoopbackHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            string trimmed = host.Trim();
            return IsLocalhostName(trimmed) || (IPAddress.TryParse(trimmed, out var ip) && IsLoopbackAddress(ip));
        }

        /// <summary>Splits "host", "host:port", "1.2.3.4:port" or "[v6]:port"; the port defaults when absent.</summary>
        public static bool TrySplit(string rawInput, ushort defaultPort, out string host, out ushort port, out string error)
        {
            host = string.Empty;
            port = defaultPort == 0 ? SessionDefaults.Port : defaultPort;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                error = "Informe um endereco IP, dominio ou IP da VPN (ex.: 127.0.0.1 ou 100.x.y.z).";
                return false;
            }

            string value = rawInput.Trim();
            if (value.StartsWith("[", StringComparison.Ordinal)) return TrySplitBracketedIpv6(value, ref port, out host, out error);
            if (IPAddress.TryParse(value, out _))
            {
                host = value;
                return true;
            }

            int colon = value.IndexOf(':');
            bool singleColon = colon >= 0 && colon == value.LastIndexOf(':');
            if (!singleColon)
            {
                host = value;
                return true;
            }
            return TrySplitHostAndPort(value, colon, ref port, out host, out error);
        }

        /// <summary>Turns user input into an address and port, using DNS when needed (IPv4 preferred).</summary>
        public static SessionEndpointResolution Resolve(string rawHostInput, ushort fallbackPort, Func<string, IPAddress[]> dnsResolver = null)
        {
            var result = new SessionEndpointResolution { Port = fallbackPort == 0 ? SessionDefaults.Port : fallbackPort };
            if (!TrySplit(rawHostInput, result.Port, out string host, out ushort port, out string splitError))
            {
                result.ErrorMessage = splitError;
                return result;
            }

            result.InputHost = host;
            result.Port = port;
            if (IPAddress.TryParse(host, out var literal)) return ResolveLiteral(result, literal);
            if (IsLocalhostName(host)) return Succeed(result, IPAddress.Loopback);
            return ResolveByDns(result, host, dnsResolver);
        }

        static SessionEndpointResolution ResolveLiteral(SessionEndpointResolution result, IPAddress literal)
        {
            IPAddress address = Unmap(literal);
            if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            {
                result.ErrorMessage = "Endereco '0.0.0.0' / '::' e de escuta no servidor. Para conectar como cliente, informe o IP real do host.";
                return result;
            }
            return Succeed(result, address);
        }

        static SessionEndpointResolution ResolveByDns(SessionEndpointResolution result, string host, Func<string, IPAddress[]> dnsResolver)
        {
            try
            {
                IPAddress[] resolved = dnsResolver != null ? dnsResolver(host) : Dns.GetHostAddresses(host);
                if (resolved == null || resolved.Length == 0)
                {
                    result.ErrorMessage = $"DNS nao retornou enderecos para '{host}'.";
                    return result;
                }
                IPAddress chosen = PickPreferred(resolved);
                if (chosen == null)
                {
                    result.ErrorMessage = $"Nenhum endereco IPv4 ou IPv6 compativel retornado pelo DNS para '{host}'.";
                    return result;
                }
                return Succeed(result, chosen);
            }
            catch (Exception ex) when (ex is SocketException || ex is ArgumentException)
            {
                result.ErrorMessage = $"Nao foi possivel resolver o endereco '{host}' (erro DNS). Confira o nome ou use o IP direto.";
                return result;
            }
        }

        // First IPv4 wins; otherwise the first IPv6.
        static IPAddress PickPreferred(IPAddress[] addresses)
        {
            IPAddress ipv4 = null;
            IPAddress ipv6 = null;
            for (int i = 0; i < addresses.Length; i++)
            {
                if (addresses[i] == null) continue;
                IPAddress candidate = Unmap(addresses[i]);
                if (candidate.AddressFamily == AddressFamily.InterNetwork && ipv4 == null) ipv4 = candidate;
                else if (candidate.AddressFamily == AddressFamily.InterNetworkV6 && ipv6 == null) ipv6 = candidate;
            }
            return ipv4 ?? ipv6;
        }

        static SessionEndpointResolution Succeed(SessionEndpointResolution result, IPAddress address)
        {
            result.Success = true;
            result.ResolvedAddress = address.ToString();
            result.Family = address.AddressFamily;
            return result;
        }

        static bool TrySplitBracketedIpv6(string value, ref ushort port, out string host, out string error)
        {
            host = string.Empty;
            error = string.Empty;
            int close = value.IndexOf(']');
            if (close <= 1)
            {
                error = "Endereco IPv6 malformado (colchetes invalidos).";
                return false;
            }
            host = value.Substring(1, close - 1);
            string tail = value.Substring(close + 1);
            if (string.IsNullOrEmpty(tail)) return true;
            if (!tail.StartsWith(":", StringComparison.Ordinal) || !TryParsePort(tail.Substring(1), out ushort parsed))
            {
                error = $"Porta invalida no endereco '{value}'.";
                return false;
            }
            port = parsed;
            return true;
        }

        static bool TrySplitHostAndPort(string value, int colon, ref ushort port, out string host, out string error)
        {
            host = string.Empty;
            error = string.Empty;
            if (!TryParsePort(value.Substring(colon + 1), out ushort parsed))
            {
                error = $"Porta UDP invalida em '{value}'. Use 1..65535.";
                return false;
            }
            host = value.Substring(0, colon).Trim();
            port = parsed;
            if (string.IsNullOrEmpty(host))
            {
                error = "Informe o hostname ou IP antes dos dois pontos (:).";
                return false;
            }
            return true;
        }

        static bool TryParsePort(string text, out ushort port)
        {
            return ushort.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) && port != 0;
        }

        static bool IsLocalhostName(string host) => string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase);

        static IPAddress Unmap(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }
}
