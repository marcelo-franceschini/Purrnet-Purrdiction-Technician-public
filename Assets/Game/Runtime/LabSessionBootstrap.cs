using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Authentication;
using PurrNet.Transports;
using UnityEngine;

namespace CapsuleGame
{
    [DefaultExecutionOrder(-1100)]
    public sealed class LabSessionBootstrap : MonoBehaviour
    {
        enum PendingStartKind : byte { None, Host, Client, Server }

#if !UNITY_SERVER
        [SerializeField] int clientFrameRate = 120;
#endif

        readonly List<string> _recentTransportErrors = new List<string>(8);
        NetworkManager _network;
        UDPTransport _transport;
        LocalLabAuthenticator _auth;
        SessionRuntimeConfig _config;
        PendingStartKind _pendingStart;
        bool _sawConnecting;
        bool _wasConnected;
        bool _userInitiatedDisconnect;
        bool _shutdownLogged;
        bool _hasLastSession;
        PendingStartKind _lastStartKind;
        string _lastHostInput = "127.0.0.1";
        ushort _lastPort = SessionConfig.DefaultPort;
        int _lastMaxPlayers = ControllerContract.MaxPlayers;
        string _lastSessionName = "CapsuleLab";
        string _lastRawToken = string.Empty;
        bool _lastAllowInternet;
        float _lastTimeout = SessionConfig.DefaultTimeoutSeconds;
        double _connectStartedAt;
        ConnectionState _lastObservedClientState = ConnectionState.Disconnected;

        public static LabSessionBootstrap Instance { get; private set; }

        public SessionRuntimeConfig RuntimeConfig => _config;
        public bool InteractiveMenuRequested { get; private set; }
        public string LastStatusError { get; private set; } = string.Empty;
        public string LastConnectionSummary { get; private set; } = "Desconectado";
        public bool CanReconnect => _hasLastSession && _lastStartKind != PendingStartKind.None;

        void Awake()
        {
            Instance = this;
            Application.runInBackground = true;
#if UNITY_SERVER
            Application.targetFrameRate = ControllerContract.TickRate;
            foreach (var cam in FindObjectsByType<Camera>()) cam.gameObject.SetActive(false);
            var overlay = GetComponent<SessionOverlay>();
            if (overlay) overlay.enabled = false;
#else
            Application.targetFrameRate = clientFrameRate;
#endif
            ConfigurePhysicsLayers();

            _network = GetComponent<NetworkManager>();
            _transport = GetComponent<UDPTransport>();
            _auth = GetComponent<LocalLabAuthenticator>();

            _config = SessionConfig.LoadFromEnvironment();
            if (_config.DeferToSmokeHarness || !_network || !_transport) return;

#if !CAPSULE_SMOKE_TESTS && CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.BeginFromArgsIfEnabled(_config.Role == SessionBootRole.DedicatedServer);
#endif

            ApplyPolicyAndTransport(_config);

            if (!string.IsNullOrEmpty(_config.ConfigError))
            {
                _network.startServerFlags = StartFlags.None;
                _network.startClientFlags = StartFlags.None;
                LastStatusError = _config.ConfigError;
                LastConnectionSummary = "Erro de configuracao";
                Debug.LogError("[CapsuleSession] " + _config.ConfigError, this);
#if UNITY_SERVER
                Application.Quit(1);
#else
                InteractiveMenuRequested = !Application.isEditor;
#endif
                return;
            }

            if (_config.Role == SessionBootRole.DedicatedServer ||
                _config.Role == SessionBootRole.Host ||
                _config.Role == SessionBootRole.Client ||
                _config.Role == SessionBootRole.InteractiveMenu)
            {
                _network.startServerFlags = StartFlags.None;
                _network.startClientFlags = StartFlags.None;
                InteractiveMenuRequested = _config.Role == SessionBootRole.InteractiveMenu;
                if (InteractiveMenuRequested)
                {
                    LastConnectionSummary = "Desconectado — escolha Hospedar, Entrar ou Lab Local";
                }
            }
        }

        void OnEnable()
        {
            Application.logMessageReceived += OnLogMessage;
            Application.quitting += HandleApplicationQuitting;
            Console.CancelKeyPress += HandleCancelKeyPress;
        }

        void OnDisable()
        {
            Application.logMessageReceived -= OnLogMessage;
            Application.quitting -= HandleApplicationQuitting;
            Console.CancelKeyPress -= HandleCancelKeyPress;
        }

        void Start()
        {
            if (_config == null || _config.DeferToSmokeHarness || !string.IsNullOrEmpty(_config.ConfigError)) return;

            string error;
            switch (_config.Role)
            {
                case SessionBootRole.DedicatedServer:
                    if (!StartDedicatedServerSession(_config, out error))
                    {
                        Debug.LogError("[CapsuleServer] Falha ao iniciar servidor dedicado: " + error, this);
                        if (Application.isBatchMode) Application.Quit(2);
                    }
                    break;
                case SessionBootRole.Host:
                    StartHostSession(
                        _config.Port,
                        _config.MaxPlayers,
                        _config.SessionName,
                        string.Empty,
                        _config.AccessMode == SessionAccessMode.PrivateInternet,
                        out error,
                        _config.RequiredTokenHash,
                        _config.TimeoutSeconds);
                    break;
                case SessionBootRole.Client:
                    StartClientSession(
                        _config.RemoteAddress,
                        _config.Port,
                        string.Empty,
                        _config.TimeoutSeconds,
                        out error,
                        _config.ClientTokenProof);
                    break;
            }
        }

        void Update()
        {
            if (_network == null || _config == null || _config.DeferToSmokeHarness) return;

            if (_pendingStart != PendingStartKind.None &&
                !_network.isServer &&
                !_network.isClient &&
                _network.clientState == ConnectionState.Disconnected)
            {
                var next = _pendingStart;
                _pendingStart = PendingStartKind.None;
                ExecutePendingStart(next);
            }

            ConnectionState state = _network.clientState;
            if (state != _lastObservedClientState)
            {
                HandleClientStateTransition(_lastObservedClientState, state);
                _lastObservedClientState = state;
            }

            if (state == ConnectionState.Connecting && !_network.isServer && _connectStartedAt > 0)
            {
                double elapsed = Time.realtimeSinceStartupAsDouble - _connectStartedAt;
                float limit = Mathf.Max(3f, _config.TimeoutSeconds) + 1.5f;
                if (elapsed > limit)
                {
                    LastStatusError = $"Tempo esgotado tentando conectar em {_config.RemoteAddress}:{_config.Port} via UDP. Confira IP/DNS/VPN, firewall (UDP {_config.Port}), port forwarding ou CGNAT.";
                    LastConnectionSummary = "Timeout UDP";
                    _sawConnecting = false;
                    _connectStartedAt = 0;
                    _network.StopClient();
                }
            }
        }

        static void ConfigurePhysicsLayers()
        {
            int players = LayerMask.NameToLayer("Player");
            if (players < 0) throw new InvalidOperationException("Player layer is required.");
            Physics.IgnoreLayerCollision(players, players, true);
            int hurt = LayerMask.NameToLayer("Hurtbox");
            if (hurt != CombatContract.HurtboxLayer) throw new InvalidOperationException("Hurtbox must occupy the contracted layer 9.");
            Physics.IgnoreLayerCollision(players, hurt, true);
            Physics.IgnoreLayerCollision(hurt, hurt, true);
        }

        void ApplyPolicyAndTransport(SessionRuntimeConfig cfg)
        {
            if (_transport)
            {
                _transport.serverPort = cfg.Port;
                _transport.maxConnections = cfg.MaxPlayers;
                // UDPTransport keeps its own no-data disconnect timeout private (default 5 s);
                // cfg.TimeoutSeconds only bounds the connection attempt in this bootstrap and the overlay.
                _transport.address = string.IsNullOrEmpty(cfg.RemoteAddress) ? "127.0.0.1" : cfg.RemoteAddress;
            }
            if (_auth)
            {
                _auth.ConfigurePolicy(cfg.AccessMode, cfg.MaxPlayers, cfg.RequiredTokenHash, cfg.ClientTokenProof);
            }
        }

        public bool StartHostSession(
            ushort port,
            int maxPlayers,
            string sessionName,
            string rawToken,
            bool allowInternet,
            out string error,
            string precomputedTokenHash = null,
            float timeoutSeconds = SessionConfig.DefaultTimeoutSeconds)
        {
            error = string.Empty;
            if (!ValidateNetworkReferences(out error)) return false;
            if (port == 0)
            {
                error = "Informe uma porta UDP valida entre 1 e 65535 (padrao: 5000).";
                LastStatusError = error;
                return false;
            }

            bool holdingSamePort = _network && _network.isServer && _transport && _transport.serverPort == port;
            if (!holdingSamePort && !TryCheckUdpPortAvailable(port, out error))
            {
                LastStatusError = error;
                LastConnectionSummary = "Porta UDP ocupada";
                return false;
            }

            string tokenHash = precomputedTokenHash ?? SessionConfig.HashToken(rawToken);
            _config.Role = SessionBootRole.Host;
            _config.AccessMode = allowInternet ? SessionAccessMode.PrivateInternet : SessionAccessMode.Loopback;
            _config.BindAddress = allowInternet ? "0.0.0.0" : "127.0.0.1";
            _config.RemoteAddress = "127.0.0.1";
            _config.Port = port;
            _config.MaxPlayers = Mathf.Clamp(maxPlayers <= 0 ? ControllerContract.MaxPlayers : maxPlayers, 1, ControllerContract.MaxPlayers);
            _config.SessionName = string.IsNullOrWhiteSpace(sessionName) ? "CapsuleLab" : sessionName.Trim();
            _config.RequiredTokenHash = tokenHash;
            _config.ClientTokenProof = tokenHash;
            _config.TimeoutSeconds = Mathf.Clamp(timeoutSeconds, 3f, 60f);

            RememberLastSession(PendingStartKind.Host, "127.0.0.1", port, _config.MaxPlayers, _config.SessionName, rawToken ?? string.Empty, allowInternet, _config.TimeoutSeconds);
            LastStatusError = string.Empty;
            _recentTransportErrors.Clear();

            QueueOrExecuteStart(PendingStartKind.Host);
            return true;
        }

        public bool StartLocalLabSession(out string error)
        {
            return StartHostSession(SessionConfig.DefaultPort, ControllerContract.MaxPlayers, "CapsuleLab Local", string.Empty, false, out error);
        }

        public bool StartClientSession(
            string hostInput,
            ushort port,
            string rawToken,
            float timeoutSeconds,
            out string error,
            string precomputedTokenProof = null)
        {
            error = string.Empty;
            if (!ValidateNetworkReferences(out error)) return false;

            var resolution = SessionConfig.ResolveEndpoint(hostInput, port);
            if (!resolution.Success)
            {
                error = resolution.ErrorMessage;
                LastStatusError = error;
                LastConnectionSummary = "Endereco / DNS invalido";
                return false;
            }

            string proof = precomputedTokenProof ?? SessionConfig.HashToken(rawToken);
            bool loopbackTarget = SessionConfig.IsLoopbackHostString(resolution.ResolvedAddress);

            _config.Role = SessionBootRole.Client;
            _config.AccessMode = loopbackTarget ? SessionAccessMode.Loopback : SessionAccessMode.PrivateInternet;
            _config.RemoteAddress = resolution.ResolvedAddress;
            _config.Port = resolution.Port;
            _config.RequiredTokenHash = string.Empty;
            _config.ClientTokenProof = proof;
            _config.TimeoutSeconds = Mathf.Clamp(timeoutSeconds, 3f, 60f);

            RememberLastSession(PendingStartKind.Client, hostInput, resolution.Port, _config.MaxPlayers, _config.SessionName, rawToken ?? string.Empty, !loopbackTarget, _config.TimeoutSeconds);
            LastStatusError = string.Empty;
            _recentTransportErrors.Clear();

            QueueOrExecuteStart(PendingStartKind.Client);
            return true;
        }

        bool StartDedicatedServerSession(SessionRuntimeConfig cfg, out string error)
        {
            error = string.Empty;
            if (!ValidateNetworkReferences(out error)) return false;
            if (!TryCheckUdpPortAvailable(cfg.Port, out error))
            {
                LastStatusError = error;
                return false;
            }

            ApplyPolicyAndTransport(cfg);
            _recentTransportErrors.Clear();
            LastStatusError = string.Empty;
            Debug.Log(FormatServerBanner(cfg));
            _network.StartServer();
            LastConnectionSummary = $"Dedicated Server | {_config.AccessMode} | {_config.BindAddress}:{_config.Port}";
            return true;
        }

        public bool ReconnectLastSession(out string error)
        {
            if (!CanReconnect)
            {
                error = "Nenhuma sessao anterior disponivel para reconectar.";
                LastStatusError = error;
                return false;
            }
            if (_lastStartKind == PendingStartKind.Host)
            {
                return StartHostSession(_lastPort, _lastMaxPlayers, _lastSessionName, _lastRawToken, _lastAllowInternet, out error, null, _lastTimeout);
            }
            if (_lastStartKind == PendingStartKind.Client)
            {
                return StartClientSession(_lastHostInput, _lastPort, _lastRawToken, _lastTimeout, out error);
            }
            error = "Reconexao indisponivel para este modo.";
            LastStatusError = error;
            return false;
        }

        public void DisconnectSession(bool userInitiated = true)
        {
            _pendingStart = PendingStartKind.None;
            _userInitiatedDisconnect = userInitiated;
            _sawConnecting = false;
            _wasConnected = false;
            _connectStartedAt = 0;

            if (_network)
            {
                if (_network.isServer) _network.StopServer();
                else if (_network.isClient || _network.clientState != ConnectionState.Disconnected) _network.StopClient();
            }

            if (userInitiated)
            {
                LastStatusError = string.Empty;
                LastConnectionSummary = "Desconectado";
            }
        }

        void QueueOrExecuteStart(PendingStartKind kind)
        {
            _userInitiatedDisconnect = false;
            _sawConnecting = false;
            _wasConnected = false;
            _connectStartedAt = 0;

            bool busy = _network.isServer || _network.isClient || _network.clientState != ConnectionState.Disconnected;
            if (busy)
            {
                if (_network.isServer) _network.StopServer();
                else _network.StopClient();
                _pendingStart = kind;
                LastConnectionSummary = "Reiniciando transporte...";
                return;
            }

            ExecutePendingStart(kind);
        }

        void ExecutePendingStart(PendingStartKind kind)
        {
            ApplyPolicyAndTransport(_config);
            if (kind == PendingStartKind.Host)
            {
                _transport.address = "127.0.0.1";
                Debug.Log(FormatServerBanner(_config));
                _network.StartHost();
                LastConnectionSummary = _config.AccessMode == SessionAccessMode.PrivateInternet
                    ? $"Host Online (PrivateInternet) | UDP {_config.Port} | {_config.SessionName}"
                    : $"Host (Lab Local) | 127.0.0.1:{_config.Port}";
            }
            else if (kind == PendingStartKind.Client)
            {
                _sawConnecting = true;
                _connectStartedAt = Time.realtimeSinceStartupAsDouble;
                LastConnectionSummary = $"Conectando em {_config.RemoteAddress}:{_config.Port}...";
                _network.StartClient();
            }
        }

        void HandleClientStateTransition(ConnectionState previous, ConnectionState current)
        {
            if (_network.isServer) return;

            if (current == ConnectionState.Connecting)
            {
                _sawConnecting = true;
                if (_connectStartedAt <= 0) _connectStartedAt = Time.realtimeSinceStartupAsDouble;
                LastConnectionSummary = $"Conectando em {_config.RemoteAddress}:{_config.Port}...";
                return;
            }

            if (current == ConnectionState.Connected)
            {
                _wasConnected = true;
                _sawConnecting = false;
                _connectStartedAt = 0;
                LastStatusError = string.Empty;
                LastConnectionSummary = $"Conectado em {_config.RemoteAddress}:{_config.Port}";
                return;
            }

            if (current == ConnectionState.Disconnected)
            {
                _connectStartedAt = 0;
                if (_userInitiatedDisconnect)
                {
                    _userInitiatedDisconnect = false;
                    _sawConnecting = false;
                    _wasConnected = false;
                    return;
                }

                if (_auth && _auth.LastDenialKind.HasValue)
                {
                    LastStatusError = FormatDenialMessage(_auth.LastDenial, _auth.LastDenialKind.Value);
                    LastConnectionSummary = "Conexao recusada pelo servidor";
                }
                else if (_wasConnected)
                {
                    LastStatusError = $"Conexao perdida com {_config.RemoteAddress}:{_config.Port}. Verifique sua rede ou clique em Reconectar.";
                    LastConnectionSummary = "Desconectado (queda de sessao)";
                }
                else if (_sawConnecting || previous == ConnectionState.Connecting)
                {
                    LastStatusError = TryExplainRecentTransportError() ??
                        $"Nao foi possivel conectar em {_config.RemoteAddress}:{_config.Port} (timeout UDP). Confira IP/VPN, firewall (UDP {_config.Port}), port forwarding ou CGNAT.";
                    LastConnectionSummary = "Falha de conexao UDP";
                }

                _sawConnecting = false;
                _wasConnected = false;
            }
        }

        string TryExplainRecentTransportError()
        {
            for (int i = _recentTransportErrors.Count - 1; i >= 0; i--)
            {
                string msg = _recentTransportErrors[i];
                if (msg.IndexOf("AddressAlreadyInUse", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    msg.IndexOf("already in use", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return $"Porta UDP {_config.Port} ja esta em uso neste dispositivo. Escolha outra porta.";
                }
            }
            return null;
        }

        void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            if (string.IsNullOrEmpty(condition)) return;
            if (_recentTransportErrors.Count >= 8) _recentTransportErrors.RemoveAt(0);
            _recentTransportErrors.Add(condition);
        }

        void HandleCancelKeyPress(object sender, ConsoleCancelEventArgs e)
        {
            HandleApplicationQuitting();
        }

        void HandleApplicationQuitting()
        {
            if (_shutdownLogged) return;
            _shutdownLogged = true;
#if !CAPSULE_SMOKE_TESTS && CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.SaveIfStarted();
#endif
            if (_network && _network.isServer)
            {
                Debug.Log("[CapsuleServer] Shutdown requested; stopping authoritative server cleanly.");
                _network.StopServer();
                Debug.Log("[CapsuleServer] Shutdown cleanly completed.");
            }
            else if (_network && _network.isClient)
            {
                _network.StopClient();
            }
        }

        bool ValidateNetworkReferences(out string error)
        {
            if (!_network || !_transport || !_auth)
            {
                error = "Componentes de rede (NetworkManager / UDPTransport / LocalLabAuthenticator) ausentes na cena.";
                return false;
            }
            error = string.Empty;
            return true;
        }

        void RememberLastSession(PendingStartKind kind, string host, ushort port, int maxPlayers, string sessionName, string rawToken, bool allowInternet, float timeout)
        {
            _hasLastSession = true;
            _lastStartKind = kind;
            _lastHostInput = host;
            _lastPort = port;
            _lastMaxPlayers = maxPlayers;
            _lastSessionName = sessionName;
            _lastRawToken = rawToken;
            _lastAllowInternet = allowInternet;
            _lastTimeout = timeout;
        }

        public static string FormatDenialMessage(LabDenial? denial, DenialKind kind)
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

        public static string FormatServerBanner(SessionRuntimeConfig cfg)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "[CapsuleServer] Ready | version={0} | protocol={1} | mode={2} | listen={3}:{4} | maxPlayers={5} | session=\"{6}\" | tokenConfigured={7} | source={8}",
                ControllerContract.Release,
                ControllerContract.Protocol,
                cfg.AccessMode,
                cfg.BindAddress,
                cfg.Port,
                cfg.MaxPlayers,
                cfg.SessionName,
                cfg.TokenConfigured,
                cfg.ConfigSource);
        }

        public static bool TryCheckUdpPortAvailable(ushort port, out string error)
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
                if (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
                {
                    error = $"Porta UDP {port} ja esta em uso por outro processo. Escolha outra porta (ex.: 5001) ou feche o servidor anterior.";
                }
                else
                {
                    error = $"Nao foi possivel abrir a porta UDP {port} ({ex.SocketErrorCode}): {ex.Message}";
                }
                return false;
            }
        }
    }
}
