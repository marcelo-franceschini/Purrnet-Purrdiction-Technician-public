using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace CapsuleGame
{
    public enum SessionAccessMode : byte
    {
        Loopback = 0,
        PrivateInternet = 1
    }

    public enum SessionBootRole : byte
    {
        Auto = 0,
        InteractiveMenu = 1,
        Host = 2,
        DedicatedServer = 3,
        Client = 4
    }

    [Serializable]
    public sealed class SessionConfigFile
    {
        public string mode = "Loopback";
        public string bindAddress = "0.0.0.0";
        public string remoteAddress = "127.0.0.1";
        public int port = 5000;
        public int maxPlayers = ControllerContract.MaxPlayers;
        public string sessionName = "CapsuleLab";
        public string token = "";
        public string tokenSha256 = "";
        public bool allowInternet = false;
        public float timeoutSeconds = 10f;
    }

    public sealed class SessionEndpointResolution
    {
        public bool Success;
        public string InputHost = "";
        public string ResolvedAddress = "";
        public AddressFamily Family = AddressFamily.Unspecified;
        public ushort Port = 5000;
        public string ErrorMessage = "";
    }

    public sealed class SessionRuntimeConfig
    {
        public SessionBootRole Role = SessionBootRole.Auto;
        public SessionAccessMode AccessMode = SessionAccessMode.Loopback;
        public bool DeferToSmokeHarness;
        public string BindAddress = "127.0.0.1";
        public string RemoteAddress = "127.0.0.1";
        public ushort Port = 5000;
        public int MaxPlayers = ControllerContract.MaxPlayers;
        public string SessionName = "CapsuleLab";
        public string RequiredTokenHash = string.Empty;
        public string ClientTokenProof = string.Empty;
        public float TimeoutSeconds = 10f;
        public string ConfigSource = "defaults";
        public string ConfigError = string.Empty;

        public bool TokenConfigured => !string.IsNullOrEmpty(RequiredTokenHash);
    }

    public static class SessionConfig
    {
        public const ushort DefaultPort = 5000;
        public const float DefaultTimeoutSeconds = 10f;

        public static bool HasArg(string flag) => HasArg(Environment.GetCommandLineArgs(), flag);

        public static bool HasArg(string[] args, string flag)
        {
            if (args == null || string.IsNullOrEmpty(flag)) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static string TryGetArgValue(string[] args, string flag)
        {
            if (args == null || string.IsNullOrEmpty(flag)) return null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length && !LooksLikeFlag(args[i + 1])) return args[i + 1];
                    return null;
                }
            }
            return null;
        }

        static bool LooksLikeFlag(string token)
        {
            if (string.IsNullOrEmpty(token) || token[0] != '-') return false;
            return token.Length > 1 && !char.IsDigit(token[1]);
        }

        public static SessionRuntimeConfig LoadFromEnvironment()
        {
#if UNITY_SERVER
            bool isServerBuild = true;
#else
            bool isServerBuild = false;
#endif
#if UNITY_EDITOR
            bool isEditor = true;
#else
            bool isEditor = false;
#endif
            return LoadFromArguments(
                Environment.GetCommandLineArgs(),
                null,
                isServerBuild,
                isEditor,
                Application.isBatchMode);
        }

        public static SessionRuntimeConfig LoadFromArguments(
            string[] args,
            string explicitSearchPath,
            bool isServerBuild,
            bool isEditor,
            bool isBatchMode)
        {
            var config = new SessionRuntimeConfig();
            args = args ?? Array.Empty<string>();
            if (HasArg(args, "-capsuleSmoke") || HasArg(args, "-labBot"))
            {
                config.DeferToSmokeHarness = true;
                config.Role = SessionBootRole.Auto;
                config.ConfigSource = "smoke-harness";
                return config;
            }

            string explicitConfig = TryGetArgValue(args, "-config");
            if (HasArg(args, "-config") && string.IsNullOrWhiteSpace(explicitConfig))
            {
                config.ConfigError = "Flag -config informada sem caminho de arquivo.";
                return config;
            }

            string configPath = null;
            if (!string.IsNullOrWhiteSpace(explicitConfig))
            {
                configPath = explicitConfig.Trim();
                if (!File.Exists(configPath))
                {
                    config.ConfigError = $"Arquivo de configuracao nao encontrado: {configPath}";
                    return config;
                }
            }
            else if (!string.IsNullOrWhiteSpace(explicitSearchPath))
            {
                if (File.Exists(explicitSearchPath)) configPath = explicitSearchPath;
            }
            else
            {
                configPath = FindDefaultConfigPath();
            }

            bool allowInternet = false;
            if (!string.IsNullOrEmpty(configPath))
            {
                if (!TryLoadFile(configPath, out var fileData, out var loadError))
                {
                    config.ConfigError = loadError;
                    config.ConfigSource = configPath;
                    return config;
                }
                config.ConfigSource = configPath;
                ApplyConfigFile(fileData, config, out allowInternet, out var fileError);
                if (!string.IsNullOrEmpty(fileError))
                {
                    config.ConfigError = fileError;
                    return config;
                }
            }

            bool forceHost = HasArg(args, "-host");
            bool forceServer = HasArg(args, "-server");
            string connectArg = TryGetArgValue(args, "-connect") ?? TryGetArgValue(args, "-address");
            bool forceClient = HasArg(args, "-connect") || HasArg(args, "-address");

            if (HasArg(args, "-port"))
            {
                string rawPort = TryGetArgValue(args, "-port");
                if (!ushort.TryParse(rawPort, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort parsedPort) || parsedPort == 0)
                {
                    config.ConfigError = $"Porta UDP invalida em -port: '{rawPort ?? ""}'. Use 1..65535.";
                    return config;
                }
                config.Port = parsedPort;
            }

            if (HasArg(args, "-maxPlayers"))
            {
                string rawMax = TryGetArgValue(args, "-maxPlayers");
                if (!int.TryParse(rawMax, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max) ||
                    max < 1 || max > ControllerContract.MaxPlayers)
                {
                    config.ConfigError = $"Valor invalido em -maxPlayers: '{rawMax ?? ""}'. Use 1..{ControllerContract.MaxPlayers}.";
                    return config;
                }
                config.MaxPlayers = max;
            }

            string nameArg = TryGetArgValue(args, "-sessionName");
            if (!string.IsNullOrWhiteSpace(nameArg)) config.SessionName = nameArg.Trim();

            if (HasArg(args, "-timeout"))
            {
                string rawTimeout = TryGetArgValue(args, "-timeout");
                if (!float.TryParse(rawTimeout, NumberStyles.Float, CultureInfo.InvariantCulture, out float timeout) || timeout < 1f || timeout > 60f)
                {
                    config.ConfigError = $"Timeout invalido em -timeout: '{rawTimeout ?? ""}'. Use 1..60s.";
                    return config;
                }
                config.TimeoutSeconds = timeout;
            }

            if (HasArg(args, "-token"))
            {
                string rawToken = TryGetArgValue(args, "-token");
                if (rawToken == null)
                {
                    config.ConfigError = "Flag -token exige um valor nao vazio.";
                    return config;
                }
                string hash = HashToken(rawToken);
                config.RequiredTokenHash = hash;
                config.ClientTokenProof = hash;
            }

            if (HasArg(args, "-allowInternet"))
            {
                string rawAllow = TryGetArgValue(args, "-allowInternet");
                if (string.IsNullOrEmpty(rawAllow))
                {
                    allowInternet = true;
                }
                else if (string.Equals(rawAllow, "true", StringComparison.OrdinalIgnoreCase) || rawAllow == "1")
                {
                    allowInternet = true;
                }
                else if (string.Equals(rawAllow, "false", StringComparison.OrdinalIgnoreCase) || rawAllow == "0")
                {
                    allowInternet = false;
                }
                else
                {
                    config.ConfigError = $"Valor invalido para -allowInternet: '{rawAllow}'. Use true/false ou omita o valor.";
                    return config;
                }
            }

            if (forceClient)
            {
                if (string.IsNullOrWhiteSpace(connectArg))
                {
                    config.ConfigError = "Flag -connect/-address exige um IP ou hostname.";
                    return config;
                }
                if (!SplitHostAndOptionalPort(connectArg, config.Port, out string cleanHost, out ushort parsedConnectPort, out string splitError))
                {
                    config.ConfigError = splitError;
                    return config;
                }
                config.RemoteAddress = cleanHost;
                if (!HasArg(args, "-port")) config.Port = parsedConnectPort;
                if (!IsLoopbackHostString(cleanHost)) allowInternet = true;
            }

            if (!string.IsNullOrEmpty(config.RequiredTokenHash)) allowInternet = true;

            config.AccessMode = allowInternet ? SessionAccessMode.PrivateInternet : SessionAccessMode.Loopback;
            if (config.AccessMode == SessionAccessMode.PrivateInternet && config.BindAddress == "127.0.0.1")
            {
                config.BindAddress = "0.0.0.0";
            }

            if (forceServer || isServerBuild)
            {
                config.Role = SessionBootRole.DedicatedServer;
            }
            else if (forceHost)
            {
                config.Role = SessionBootRole.Host;
            }
            else if (forceClient)
            {
                config.Role = SessionBootRole.Client;
            }
            else if (!isEditor && !isBatchMode)
            {
                config.Role = SessionBootRole.InteractiveMenu;
            }
            else
            {
                config.Role = SessionBootRole.Auto;
            }

            return config;
        }

        static string FindDefaultConfigPath()
        {
            var candidates = new List<string>();
            string appImage = Environment.GetEnvironmentVariable("APPIMAGE");
            if (!string.IsNullOrEmpty(appImage))
            {
                string dir = Path.GetDirectoryName(appImage);
                if (!string.IsNullOrEmpty(dir)) candidates.Add(Path.Combine(dir, "server-config.json"));
            }
            if (!string.IsNullOrEmpty(Application.dataPath))
            {
                var parent = Directory.GetParent(Application.dataPath);
                if (parent != null) candidates.Add(Path.Combine(parent.FullName, "server-config.json"));
            }
            string cwd = Directory.GetCurrentDirectory();
            if (!string.IsNullOrEmpty(cwd)) candidates.Add(Path.Combine(cwd, "server-config.json"));
            if (!string.IsNullOrEmpty(Application.persistentDataPath))
            {
                candidates.Add(Path.Combine(Application.persistentDataPath, "server-config.json"));
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                if (File.Exists(candidates[i])) return candidates[i];
            }
            return null;
        }

        static bool TryLoadFile(string path, out SessionConfigFile data, out string error)
        {
            data = null;
            error = string.Empty;
            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                data = JsonUtility.FromJson<SessionConfigFile>(raw);
                if (data == null)
                {
                    error = $"Arquivo de configuracao vazio ou invalido: {path}";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = $"Erro ao ler '{path}': {ex.Message}";
                return false;
            }
        }

        static void ApplyConfigFile(SessionConfigFile fileData, SessionRuntimeConfig target, out bool allowInternet, out string error)
        {
            error = string.Empty;
            bool modeInternet = string.Equals(fileData.mode?.Trim(), "PrivateInternet", StringComparison.OrdinalIgnoreCase);
            bool modeLoopback = string.IsNullOrWhiteSpace(fileData.mode) || string.Equals(fileData.mode.Trim(), "Loopback", StringComparison.OrdinalIgnoreCase);
            if (!modeInternet && !modeLoopback)
            {
                allowInternet = false;
                error = $"Modo invalido no config ('{fileData.mode}'): use 'Loopback' ou 'PrivateInternet'.";
                return;
            }

            allowInternet = fileData.allowInternet || modeInternet;
            if (fileData.port > 0 && fileData.port <= ushort.MaxValue)
            {
                target.Port = (ushort)fileData.port;
            }
            else if (fileData.port != 0)
            {
                error = $"Porta invalida no config ({fileData.port}): use 1..65535.";
                return;
            }

            target.MaxPlayers = Mathf.Clamp(fileData.maxPlayers <= 0 ? ControllerContract.MaxPlayers : fileData.maxPlayers, 1, ControllerContract.MaxPlayers);
            target.SessionName = string.IsNullOrWhiteSpace(fileData.sessionName) ? "CapsuleLab" : fileData.sessionName.Trim();
            target.BindAddress = string.IsNullOrWhiteSpace(fileData.bindAddress) ? (allowInternet ? "0.0.0.0" : "127.0.0.1") : fileData.bindAddress.Trim();
            target.RemoteAddress = string.IsNullOrWhiteSpace(fileData.remoteAddress) ? "127.0.0.1" : fileData.remoteAddress.Trim();
            target.TimeoutSeconds = Mathf.Clamp(fileData.timeoutSeconds <= 0 ? DefaultTimeoutSeconds : fileData.timeoutSeconds, 3f, 60f);

            if (!string.IsNullOrEmpty(fileData.token))
            {
                string hash = HashToken(fileData.token);
                target.RequiredTokenHash = hash;
                target.ClientTokenProof = hash;
            }
            else if (!string.IsNullOrWhiteSpace(fileData.tokenSha256))
            {
                if (!NormalizeTokenSha256(fileData.tokenSha256, out string normalized))
                {
                    error = "Campo tokenSha256 invalido: deve conter exatamente 64 caracteres hexadecimais SHA-256.";
                    return;
                }
                target.RequiredTokenHash = normalized;
                target.ClientTokenProof = normalized;
            }
        }

        public static string HashToken(string rawToken)
        {
            if (string.IsNullOrEmpty(rawToken)) return string.Empty;
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(rawToken));
                var sb = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        public static bool NormalizeTokenSha256(string hex, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string trimmed = hex.Trim();
            if (trimmed.Length != 64) return false;
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex) return false;
            }
            normalized = trimmed.ToLowerInvariant();
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        public static bool FixedTimeEquals(string expected, string actual)
        {
            if (string.IsNullOrEmpty(expected)) return string.IsNullOrEmpty(actual);
            if (string.IsNullOrEmpty(actual)) return false;
            byte[] a = Encoding.UTF8.GetBytes(expected);
            byte[] b = Encoding.UTF8.GetBytes(actual);
            int max = Math.Max(a.Length, b.Length);
            int diff = a.Length ^ b.Length;
            for (int i = 0; i < max; i++)
            {
                byte ba = i < a.Length ? a[i] : (byte)0;
                byte bb = i < b.Length ? b[i] : (byte)0;
                diff |= ba ^ bb;
            }
            return diff == 0;
        }

        public static bool IsLoopbackAddress(IPAddress address)
        {
            if (address == null) return false;
            IPAddress normalized = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
            return IPAddress.IsLoopback(normalized);
        }

        public static bool IsLoopbackHostString(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            string trimmed = host.Trim();
            if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase)) return true;
            return IPAddress.TryParse(trimmed, out var ip) && IsLoopbackAddress(ip);
        }

        public static bool SplitHostAndOptionalPort(string rawInput, ushort defaultPort, out string host, out ushort port, out string error)
        {
            host = string.Empty;
            port = defaultPort == 0 ? DefaultPort : defaultPort;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                error = "Informe um endereco IP, dominio ou IP da VPN (ex.: 127.0.0.1 ou 100.x.y.z).";
                return false;
            }

            string value = rawInput.Trim();
            if (value.StartsWith("[", StringComparison.Ordinal))
            {
                int close = value.IndexOf(']');
                if (close <= 1)
                {
                    error = "Endereco IPv6 malformado (colchetes invalidos).";
                    return false;
                }
                host = value.Substring(1, close - 1);
                string tail = value.Substring(close + 1);
                if (!string.IsNullOrEmpty(tail))
                {
                    if (!tail.StartsWith(":", StringComparison.Ordinal) ||
                        !ushort.TryParse(tail.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort p) || p == 0)
                    {
                        error = $"Porta invalida no endereco '{value}'.";
                        return false;
                    }
                    port = p;
                }
                return true;
            }

            if (IPAddress.TryParse(value, out _))
            {
                host = value;
                return true;
            }

            int firstColon = value.IndexOf(':');
            int lastColon = value.LastIndexOf(':');
            if (firstColon >= 0 && firstColon == lastColon)
            {
                string portPart = value.Substring(firstColon + 1);
                if (!ushort.TryParse(portPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort p) || p == 0)
                {
                    error = $"Porta UDP invalida em '{value}'. Use 1..65535.";
                    return false;
                }
                host = value.Substring(0, firstColon).Trim();
                port = p;
                if (string.IsNullOrEmpty(host))
                {
                    error = "Informe o hostname ou IP antes dos dois pontos (:).";
                    return false;
                }
                return true;
            }

            host = value;
            return true;
        }

        public static SessionEndpointResolution ResolveEndpoint(
            string rawHostInput,
            ushort fallbackPort,
            Func<string, IPAddress[]> dnsResolver = null)
        {
            var result = new SessionEndpointResolution { Port = fallbackPort == 0 ? DefaultPort : fallbackPort };
            if (!SplitHostAndOptionalPort(rawHostInput, result.Port, out string host, out ushort port, out string splitError))
            {
                result.ErrorMessage = splitError;
                return result;
            }

            result.InputHost = host;
            result.Port = port;

            if (IPAddress.TryParse(host, out var literal))
            {
                IPAddress normalized = literal.IsIPv4MappedToIPv6 ? literal.MapToIPv4() : literal;
                if (normalized.Equals(IPAddress.Any) || normalized.Equals(IPAddress.IPv6Any))
                {
                    result.ErrorMessage = "Endereco '0.0.0.0' / '::' e de escuta no servidor. Para conectar como cliente, informe o IP real do host.";
                    return result;
                }
                result.Success = true;
                result.ResolvedAddress = normalized.ToString();
                result.Family = normalized.AddressFamily;
                return result;
            }

            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                result.Success = true;
                result.ResolvedAddress = "127.0.0.1";
                result.Family = AddressFamily.InterNetwork;
                return result;
            }

            try
            {
                IPAddress[] resolved = dnsResolver != null ? dnsResolver(host) : Dns.GetHostAddresses(host);
                if (resolved == null || resolved.Length == 0)
                {
                    result.ErrorMessage = $"DNS nao retornou enderecos para '{host}'.";
                    return result;
                }

                IPAddress ipv4 = null;
                IPAddress ipv6 = null;
                for (int i = 0; i < resolved.Length; i++)
                {
                    IPAddress candidate = resolved[i];
                    if (candidate == null) continue;
                    if (candidate.IsIPv4MappedToIPv6) candidate = candidate.MapToIPv4();
                    if (candidate.AddressFamily == AddressFamily.InterNetwork && ipv4 == null) ipv4 = candidate;
                    else if (candidate.AddressFamily == AddressFamily.InterNetworkV6 && ipv6 == null) ipv6 = candidate;
                }

                IPAddress chosen = ipv4 ?? ipv6;
                if (chosen == null)
                {
                    result.ErrorMessage = $"Nenhum endereco IPv4 ou IPv6 compativel retornado pelo DNS para '{host}'.";
                    return result;
                }

                result.Success = true;
                result.ResolvedAddress = chosen.ToString();
                result.Family = chosen.AddressFamily;
                return result;
            }
            catch (Exception ex) when (ex is SocketException || ex is ArgumentException)
            {
                result.ErrorMessage = $"Nao foi possivel resolver o endereco '{host}' (erro DNS). Confira o nome ou use o IP direto.";
                return result;
            }
        }
    }
}
