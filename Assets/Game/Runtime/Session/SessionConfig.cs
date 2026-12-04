using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace CapsuleGame
{
    /// <summary>
    /// Builds the effective <see cref="SessionRuntimeConfig"/>: defaults, then server-config.json, then the command line.
    /// A step that fails stores its message in <see cref="SessionRuntimeConfig.ConfigError"/> and stops the load.
    /// </summary>
    public static class SessionConfig
    {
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
            string endpoint = !isServerBuild && !isEditor && !Application.isBatchMode ? ReadBuiltClientEndpoint() : null;
            return LoadFromArguments(CommandLineArguments.Current, null, isServerBuild, isEditor, Application.isBatchMode, endpoint);
        }

        static string ReadBuiltClientEndpoint()
        {
            var directory = Directory.GetParent(Application.dataPath);
            if (directory == null) return null;
            string path = Path.Combine(directory.FullName, "client-endpoint.txt");
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }

        public static SessionRuntimeConfig LoadFromArguments(string[] args, string explicitSearchPath, bool isServerBuild, bool isEditor,
            bool isBatchMode, string builtClientEndpoint = null)
        {
            args = args ?? Array.Empty<string>();
            var config = new SessionRuntimeConfig();
            if (IsSmokeHarness(args))
            {
                config.DeferToSmokeHarness = true;
                config.ConfigSource = "smoke-harness";
                return config;
            }

            bool allowInternet = false;
            if (!TryApplyConfigFile(args, explicitSearchPath, config, ref allowInternet)) return config;
            if (!TryApplyCommandLine(args, config, ref allowInternet)) return config;

            bool useBuiltEndpoint = !isServerBuild && !isEditor && !isBatchMode && !IsClientRequested(args) &&
                !CommandLineArguments.Has(args, "-server") && !CommandLineArguments.Has(args, "-host") && builtClientEndpoint != null;
            if (useBuiltEndpoint)
            {
                if (!SessionEndpoint.TrySplit(builtClientEndpoint, config.Port, out string host, out ushort port, out string error))
                {
                    config.ConfigError = error;
                    return config;
                }
                config.RemoteAddress = host;
                if (!CommandLineArguments.Has(args, "-port")) config.Port = port;
                if (!SessionEndpoint.IsLoopbackHost(host)) allowInternet = true;
            }

            ApplyAccessMode(config, allowInternet);
            config.Role = useBuiltEndpoint ? SessionBootRole.Client : ResolveRole(args, isServerBuild, isEditor, isBatchMode);
            return config;
        }

        static bool IsSmokeHarness(string[] args)
        {
            return CommandLineArguments.Has(args, "-capsuleSmoke") || CommandLineArguments.Has(args, "-labBot");
        }

        // ---- config file --------------------------------------------------------------------------------------

        static bool TryApplyConfigFile(string[] args, string explicitSearchPath, SessionRuntimeConfig config, ref bool allowInternet)
        {
            if (!TryResolveConfigPath(args, explicitSearchPath, config, out string path)) return false;
            if (string.IsNullOrEmpty(path)) return true;

            config.ConfigSource = path;
            if (!SessionConfigFileReader.TryRead(path, out var file, out string readError))
            {
                config.ConfigError = readError;
                return false;
            }
            if (!SessionConfigFileReader.TryApply(file, config, out allowInternet, out string applyError))
            {
                config.ConfigError = applyError;
                return false;
            }
            return true;
        }

        static bool TryResolveConfigPath(string[] args, string explicitSearchPath, SessionRuntimeConfig config, out string path)
        {
            path = null;
            string explicitConfig = CommandLineArguments.TryGetValue(args, "-config");
            if (CommandLineArguments.Has(args, "-config") && string.IsNullOrWhiteSpace(explicitConfig))
            {
                config.ConfigError = "Flag -config informada sem caminho de arquivo.";
                return false;
            }
            if (!string.IsNullOrWhiteSpace(explicitConfig))
            {
                path = explicitConfig.Trim();
                if (File.Exists(path)) return true;
                config.ConfigError = $"Arquivo de configuracao nao encontrado: {path}";
                return false;
            }
            if (!string.IsNullOrWhiteSpace(explicitSearchPath))
            {
                path = File.Exists(explicitSearchPath) ? explicitSearchPath : null;
                return true;
            }
            path = SessionConfigFileReader.FindDefaultPath();
            return true;
        }

        // ---- command line -------------------------------------------------------------------------------------

        static bool TryApplyCommandLine(string[] args, SessionRuntimeConfig config, ref bool allowInternet)
        {
            if (!TryApplyPort(args, config)) return false;
            if (!TryApplyMaxPlayers(args, config)) return false;
            ApplySessionName(args, config);
            if (!TryApplyTimeout(args, config)) return false;
            if (!TryApplyToken(args, config)) return false;
            if (!TryApplyAllowInternet(args, config, ref allowInternet)) return false;
            if (!TryApplyConnect(args, config, ref allowInternet)) return false;
            if (config.TokenConfigured) allowInternet = true;
            return true;
        }

        static bool TryApplyPort(string[] args, SessionRuntimeConfig config)
        {
            if (!CommandLineArguments.Has(args, "-port")) return true;
            string raw = CommandLineArguments.TryGetValue(args, "-port");
            if (!ushort.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort port) || port == 0)
            {
                config.ConfigError = $"Porta UDP invalida em -port: '{raw ?? ""}'. Use 1..65535.";
                return false;
            }
            config.Port = port;
            return true;
        }

        static bool TryApplyMaxPlayers(string[] args, SessionRuntimeConfig config)
        {
            if (!CommandLineArguments.Has(args, "-maxPlayers")) return true;
            string raw = CommandLineArguments.TryGetValue(args, "-maxPlayers");
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max) || max < 1 || max > ControllerContract.MaxPlayers)
            {
                config.ConfigError = $"Valor invalido em -maxPlayers: '{raw ?? ""}'. Use 1..{ControllerContract.MaxPlayers}.";
                return false;
            }
            config.MaxPlayers = max;
            return true;
        }

        static void ApplySessionName(string[] args, SessionRuntimeConfig config)
        {
            string name = CommandLineArguments.TryGetValue(args, "-sessionName");
            if (!string.IsNullOrWhiteSpace(name)) config.SessionName = name.Trim();
        }

        static bool TryApplyTimeout(string[] args, SessionRuntimeConfig config)
        {
            if (!CommandLineArguments.Has(args, "-timeout")) return true;
            string raw = CommandLineArguments.TryGetValue(args, "-timeout");
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) ||
                float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 1f || seconds > 60f)
            {
                config.ConfigError = $"Timeout invalido em -timeout: '{raw ?? ""}'. Use 1..60s.";
                return false;
            }
            config.TimeoutSeconds = seconds;
            return true;
        }

        static bool TryApplyToken(string[] args, SessionRuntimeConfig config)
        {
            if (!CommandLineArguments.Has(args, "-token")) return true;
            string raw = CommandLineArguments.TryGetValue(args, "-token");
            if (raw == null)
            {
                config.ConfigError = "Flag -token exige um valor nao vazio.";
                return false;
            }
            config.RequiredTokenHash = SessionToken.Hash(raw);
            config.ClientTokenProof = config.RequiredTokenHash;
            return true;
        }

        // Bare flag means true; otherwise true/1 or false/0.
        static bool TryApplyAllowInternet(string[] args, SessionRuntimeConfig config, ref bool allowInternet)
        {
            if (!CommandLineArguments.Has(args, "-allowInternet")) return true;
            string raw = CommandLineArguments.TryGetValue(args, "-allowInternet");
            if (string.IsNullOrEmpty(raw) || IsTrue(raw)) allowInternet = true;
            else if (IsFalse(raw)) allowInternet = false;
            else
            {
                config.ConfigError = $"Valor invalido para -allowInternet: '{raw}'. Use true/false ou omita o valor.";
                return false;
            }
            return true;
        }

        static bool TryApplyConnect(string[] args, SessionRuntimeConfig config, ref bool allowInternet)
        {
            if (!IsClientRequested(args)) return true;
            string target = CommandLineArguments.TryGetValue(args, "-connect") ?? CommandLineArguments.TryGetValue(args, "-address");
            if (string.IsNullOrWhiteSpace(target))
            {
                config.ConfigError = "Flag -connect/-address exige um IP ou hostname.";
                return false;
            }
            if (!SessionEndpoint.TrySplit(target, config.Port, out string host, out ushort port, out string error))
            {
                config.ConfigError = error;
                return false;
            }
            config.RemoteAddress = host;
            if (!CommandLineArguments.Has(args, "-port")) config.Port = port;
            if (!SessionEndpoint.IsLoopbackHost(host)) allowInternet = true;
            return true;
        }

        // ---- result -------------------------------------------------------------------------------------------

        static void ApplyAccessMode(SessionRuntimeConfig config, bool allowInternet)
        {
            config.AccessMode = allowInternet ? SessionAccessMode.PrivateInternet : SessionAccessMode.Loopback;
            if (config.AccessMode == SessionAccessMode.PrivateInternet && config.BindAddress == SessionDefaults.LoopbackAddress)
            {
                config.BindAddress = SessionDefaults.AnyAddress;
            }
        }

        // Server beats host beats client; a desktop player with no flags shows the menu.
        static SessionBootRole ResolveRole(string[] args, bool isServerBuild, bool isEditor, bool isBatchMode)
        {
            if (CommandLineArguments.Has(args, "-server") || isServerBuild) return SessionBootRole.DedicatedServer;
            if (CommandLineArguments.Has(args, "-host")) return SessionBootRole.Host;
            if (IsClientRequested(args)) return SessionBootRole.Client;
            return !isEditor && !isBatchMode ? SessionBootRole.InteractiveMenu : SessionBootRole.Auto;
        }

        static bool IsClientRequested(string[] args)
        {
            return CommandLineArguments.Has(args, "-connect") || CommandLineArguments.Has(args, "-address");
        }

        static bool IsTrue(string value) => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || value == "1";

        static bool IsFalse(string value) => string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) || value == "0";
    }
}
