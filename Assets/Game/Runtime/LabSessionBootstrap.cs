using System;
using System.Collections.Generic;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace CapsuleGame
{
    /// <summary>
    /// Applies the session settings at runtime (the scene's serialized transport values stay untouched), starts the
    /// network as server, host or client, and keeps the player-facing connection status.
    /// </summary>
    [DefaultExecutionOrder(-1100)]
    public sealed class LabSessionBootstrap : MonoBehaviour
    {
        const int MaxRememberedTransportErrors = 8;
        const float MinTimeoutSeconds = 3f;
        const float MaxTimeoutSeconds = 60f;
        const float ConnectTimeoutGraceSeconds = 1.5f;

#if !UNITY_SERVER
        [SerializeField] int clientFrameRate = 120;
#endif

        readonly List<string> _recentTransportErrors = new List<string>(MaxRememberedTransportErrors);
        NetworkManager _network;
        UDPTransport _transport;
        LocalLabAuthenticator _auth;
        SessionRuntimeConfig _config;
        RememberedSession _remembered;
        SessionStartKind _pendingStart;
        bool _sawConnecting;
        bool _wasConnected;
        bool _userInitiatedDisconnect;
        bool _shutdownLogged;
        double _connectStartedAt;
        ConnectionState _lastObservedClientState = ConnectionState.Disconnected;

        public static LabSessionBootstrap Instance { get; private set; }

        public SessionRuntimeConfig RuntimeConfig => _config;
        public bool InteractiveMenuRequested { get; private set; }
        public string LastStatusError { get; private set; } = string.Empty;
        public string LastConnectionSummary { get; private set; } = "Desconectado";
        public bool CanReconnect => _remembered != null && _remembered.Kind != SessionStartKind.None;

        // ---- Unity lifecycle ----------------------------------------------------------------------------------

        void Awake()
        {
            Instance = this;
            Application.runInBackground = true;
            ConfigureFrameRate();
            ConfigurePhysicsLayers();
            ResolveNetworkComponents();

            _config = SessionConfig.LoadFromEnvironment();
            if (_config.DeferToSmokeHarness || !_network || !_transport) return;

            BeginInputDiagnostics();
            ApplyPolicyAndTransport(_config);
            if (_config.HasError)
            {
                RejectInvalidConfiguration();
                return;
            }
            ApplyBootRole();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
            if (_config == null || _config.DeferToSmokeHarness || _config.HasError) return;
            StartConfiguredRole();
        }

        void Update()
        {
            if (_network == null || _config == null || _config.DeferToSmokeHarness) return;
            RunPendingStartWhenTransportIsIdle();
            ObserveClientState();
            EnforceConnectTimeout();
        }

        // ---- boot ---------------------------------------------------------------------------------------------

        void ConfigureFrameRate()
        {
#if UNITY_SERVER
            Application.targetFrameRate = ControllerContract.TickRate;
            foreach (var cam in FindObjectsByType<Camera>()) cam.gameObject.SetActive(false);
            var overlay = GetComponent<SessionOverlay>();
            if (overlay) overlay.enabled = false;
#else
            Application.targetFrameRate = clientFrameRate;
#endif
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

        void ResolveNetworkComponents()
        {
            _network = GetComponent<NetworkManager>();
            _transport = GetComponent<UDPTransport>();
#if LAB_CAPACITY_100
            // Capacity-ramp variant: the authored transport admits 30; raise it before the server starts.
            if (_transport) _transport.maxConnections = ControllerContract.MaxPlayers;
#endif
            _auth = GetComponent<LocalLabAuthenticator>();
        }

        void BeginInputDiagnostics()
        {
#if !CAPSULE_SMOKE_TESTS && CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.BeginFromArgsIfEnabled(_config.Role == SessionBootRole.DedicatedServer);
#endif
        }

        void RejectInvalidConfiguration()
        {
            DisableAutoStart();
            LastStatusError = _config.ConfigError;
            LastConnectionSummary = "Erro de configuracao";
            Debug.LogError("[CapsuleSession] " + _config.ConfigError, this);
#if UNITY_SERVER
            Application.Quit(1);
#else
            InteractiveMenuRequested = !Application.isEditor;
#endif
        }

        // Any explicit role replaces the scene's auto-start flags; Auto keeps the laboratory behaviour.
        void ApplyBootRole()
        {
            if (_config.Role == SessionBootRole.Auto) return;
            DisableAutoStart();
            InteractiveMenuRequested = _config.Role == SessionBootRole.InteractiveMenu;
            if (InteractiveMenuRequested) LastConnectionSummary = "Desconectado — escolha Hospedar, Entrar ou Lab Local";
        }

        void DisableAutoStart()
        {
            _network.startServerFlags = StartFlags.None;
            _network.startClientFlags = StartFlags.None;
        }

        void StartConfiguredRole()
        {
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
                    StartHostSession(_config.Port, _config.MaxPlayers, _config.SessionName, string.Empty,
                        _config.AccessMode == SessionAccessMode.PrivateInternet, out error, _config.RequiredTokenHash, _config.TimeoutSeconds);
                    break;
                case SessionBootRole.Client:
                    StartClientSession(_config.RemoteAddress, _config.Port, string.Empty, _config.TimeoutSeconds, out error, _config.ClientTokenProof);
                    break;
            }
        }

        void ApplyPolicyAndTransport(SessionRuntimeConfig cfg)
        {
            if (_transport)
            {
                _transport.serverPort = cfg.Port;
                _transport.maxConnections = cfg.MaxPlayers;
                // UDPTransport keeps its own no-data disconnect timeout private (default 5 s);
                // cfg.TimeoutSeconds only bounds the connection attempt in this bootstrap and the overlay.
                _transport.address = string.IsNullOrEmpty(cfg.RemoteAddress) ? SessionDefaults.LoopbackAddress : cfg.RemoteAddress;
            }
            if (_auth) _auth.ConfigurePolicy(cfg.AccessMode, cfg.MaxPlayers, cfg.RequiredTokenHash, cfg.ClientTokenProof);
        }

        // ---- starting sessions (called by the UI and by the boot role) -----------------------------------------

        public bool StartHostSession(
            ushort port,
            int maxPlayers,
            string sessionName,
            string rawToken,
            bool allowInternet,
            out string error,
            string precomputedTokenHash = null,
            float timeoutSeconds = SessionDefaults.TimeoutSeconds)
        {
            if (!ValidateNetworkReferences(out error)) return false;
            if (port == 0)
            {
                error = "Informe uma porta UDP valida entre 1 e 65535 (padrao: 5000).";
                LastStatusError = error;
                return false;
            }

            bool holdingSamePort = _network && _network.isServer && _transport && _transport.serverPort == port;
            if (!holdingSamePort && !UdpPortProbe.TryCheckAvailable(port, out error))
            {
                LastStatusError = error;
                LastConnectionSummary = "Porta UDP ocupada";
                return false;
            }

            string tokenHash = precomputedTokenHash ?? SessionToken.Hash(rawToken);
            ApplyHostSettings(port, maxPlayers, sessionName, allowInternet, tokenHash, timeoutSeconds);
            Remember(SessionStartKind.Host, SessionDefaults.LoopbackAddress, port, rawToken, allowInternet);
            BeginStart(SessionStartKind.Host);
            return true;
        }

        public bool StartLocalLabSession(out string error)
        {
            return StartHostSession(SessionDefaults.Port, ControllerContract.MaxPlayers, "CapsuleLab Local", string.Empty, false, out error);
        }

        public bool StartClientSession(
            string hostInput,
            ushort port,
            string rawToken,
            float timeoutSeconds,
            out string error,
            string precomputedTokenProof = null)
        {
            if (!ValidateNetworkReferences(out error)) return false;

            var resolution = SessionEndpoint.Resolve(hostInput, port);
            if (!resolution.Success)
            {
                error = resolution.ErrorMessage;
                LastStatusError = error;
                LastConnectionSummary = "Endereco / DNS invalido";
                return false;
            }

            string proof = precomputedTokenProof ?? SessionToken.Hash(rawToken);
            bool loopbackTarget = SessionEndpoint.IsLoopbackHost(resolution.ResolvedAddress);
            ApplyClientSettings(resolution, loopbackTarget, proof, timeoutSeconds);
            Remember(SessionStartKind.Client, hostInput, resolution.Port, rawToken, !loopbackTarget);
            BeginStart(SessionStartKind.Client);
            return true;
        }

        bool StartDedicatedServerSession(SessionRuntimeConfig cfg, out string error)
        {
            if (!ValidateNetworkReferences(out error)) return false;
            if (!UdpPortProbe.TryCheckAvailable(cfg.Port, out error))
            {
                LastStatusError = error;
                return false;
            }

            ApplyPolicyAndTransport(cfg);
            _recentTransportErrors.Clear();
            LastStatusError = string.Empty;
            Debug.Log(SessionMessages.ServerBanner(cfg));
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
            var last = _remembered;
            if (last.Kind == SessionStartKind.Host)
            {
                return StartHostSession(last.Port, last.MaxPlayers, last.SessionName, last.RawToken, last.AllowInternet, out error, null, last.TimeoutSeconds);
            }
            if (last.Kind == SessionStartKind.Client)
            {
                return StartClientSession(last.HostInput, last.Port, last.RawToken, last.TimeoutSeconds, out error);
            }
            error = "Reconexao indisponivel para este modo.";
            LastStatusError = error;
            return false;
        }

        public void DisconnectSession(bool userInitiated = true)
        {
            _pendingStart = SessionStartKind.None;
            _userInitiatedDisconnect = userInitiated;
            ResetConnectionProgress();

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

        void ApplyHostSettings(ushort port, int maxPlayers, string sessionName, bool allowInternet, string tokenHash, float timeoutSeconds)
        {
            _config.Role = SessionBootRole.Host;
            _config.AccessMode = allowInternet ? SessionAccessMode.PrivateInternet : SessionAccessMode.Loopback;
            _config.BindAddress = allowInternet ? SessionDefaults.AnyAddress : SessionDefaults.LoopbackAddress;
            _config.RemoteAddress = SessionDefaults.LoopbackAddress;
            _config.Port = port;
            _config.MaxPlayers = Mathf.Clamp(maxPlayers <= 0 ? ControllerContract.MaxPlayers : maxPlayers, 1, ControllerContract.MaxPlayers);
            _config.SessionName = string.IsNullOrWhiteSpace(sessionName) ? SessionDefaults.SessionName : sessionName.Trim();
            _config.RequiredTokenHash = tokenHash;
            _config.ClientTokenProof = tokenHash;
            _config.TimeoutSeconds = Mathf.Clamp(timeoutSeconds, MinTimeoutSeconds, MaxTimeoutSeconds);
        }

        void ApplyClientSettings(SessionEndpointResolution resolution, bool loopbackTarget, string proof, float timeoutSeconds)
        {
            _config.Role = SessionBootRole.Client;
            _config.AccessMode = loopbackTarget ? SessionAccessMode.Loopback : SessionAccessMode.PrivateInternet;
            _config.RemoteAddress = resolution.ResolvedAddress;
            _config.Port = resolution.Port;
            _config.RequiredTokenHash = string.Empty;
            _config.ClientTokenProof = proof;
            _config.TimeoutSeconds = Mathf.Clamp(timeoutSeconds, MinTimeoutSeconds, MaxTimeoutSeconds);
        }

        void Remember(SessionStartKind kind, string hostInput, ushort port, string rawToken, bool allowInternet)
        {
            _remembered = new RememberedSession
            {
                Kind = kind,
                HostInput = hostInput,
                Port = port,
                MaxPlayers = _config.MaxPlayers,
                SessionName = _config.SessionName,
                RawToken = rawToken ?? string.Empty,
                AllowInternet = allowInternet,
                TimeoutSeconds = _config.TimeoutSeconds
            };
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

        // ---- start sequencing ---------------------------------------------------------------------------------

        void BeginStart(SessionStartKind kind)
        {
            LastStatusError = string.Empty;
            _recentTransportErrors.Clear();
            QueueOrExecuteStart(kind);
        }

        // A running transport must stop first; the start then runs from Update once it is idle.
        void QueueOrExecuteStart(SessionStartKind kind)
        {
            _userInitiatedDisconnect = false;
            ResetConnectionProgress();

            bool busy = _network.isServer || _network.isClient || _network.clientState != ConnectionState.Disconnected;
            if (!busy)
            {
                ExecuteStart(kind);
                return;
            }
            if (_network.isServer) _network.StopServer();
            else _network.StopClient();
            _pendingStart = kind;
            LastConnectionSummary = "Reiniciando transporte...";
        }

        void RunPendingStartWhenTransportIsIdle()
        {
            if (_pendingStart == SessionStartKind.None || _network.isServer || _network.isClient ||
                _network.clientState != ConnectionState.Disconnected) return;
            var next = _pendingStart;
            _pendingStart = SessionStartKind.None;
            ExecuteStart(next);
        }

        void ExecuteStart(SessionStartKind kind)
        {
            ApplyPolicyAndTransport(_config);
            if (kind == SessionStartKind.Host)
            {
                _transport.address = SessionDefaults.LoopbackAddress;
                Debug.Log(SessionMessages.ServerBanner(_config));
                _network.StartHost();
                LastConnectionSummary = _config.AccessMode == SessionAccessMode.PrivateInternet
                    ? $"Host Online (PrivateInternet) | UDP {_config.Port} | {_config.SessionName}"
                    : $"Host (Lab Local) | {SessionDefaults.LoopbackAddress}:{_config.Port}";
            }
            else if (kind == SessionStartKind.Client)
            {
                _sawConnecting = true;
                _connectStartedAt = Time.realtimeSinceStartupAsDouble;
                LastConnectionSummary = ConnectingSummary();
                _network.StartClient();
            }
        }

        void ResetConnectionProgress()
        {
            _sawConnecting = false;
            _wasConnected = false;
            _connectStartedAt = 0;
        }

        // ---- connection status --------------------------------------------------------------------------------

        void ObserveClientState()
        {
            ConnectionState state = _network.clientState;
            if (state == _lastObservedClientState) return;
            HandleClientStateTransition(_lastObservedClientState, state);
            _lastObservedClientState = state;
        }

        void EnforceConnectTimeout()
        {
            if (_network.clientState != ConnectionState.Connecting || _network.isServer || _connectStartedAt <= 0) return;
            double elapsed = Time.realtimeSinceStartupAsDouble - _connectStartedAt;
            if (elapsed <= Mathf.Max(MinTimeoutSeconds, _config.TimeoutSeconds) + ConnectTimeoutGraceSeconds) return;

            LastStatusError = SessionMessages.ConnectTimeout(_config);
            LastConnectionSummary = "Timeout UDP";
            _sawConnecting = false;
            _connectStartedAt = 0;
            _network.StopClient();
        }

        void HandleClientStateTransition(ConnectionState previous, ConnectionState current)
        {
            if (_network.isServer) return;
            switch (current)
            {
                case ConnectionState.Connecting:
                    OnConnecting();
                    break;
                case ConnectionState.Connected:
                    OnConnected();
                    break;
                case ConnectionState.Disconnected:
                    OnDisconnected(previous);
                    break;
            }
        }

        void OnConnecting()
        {
            _sawConnecting = true;
            if (_connectStartedAt <= 0) _connectStartedAt = Time.realtimeSinceStartupAsDouble;
            LastConnectionSummary = ConnectingSummary();
        }

        void OnConnected()
        {
            _wasConnected = true;
            _sawConnecting = false;
            _connectStartedAt = 0;
            LastStatusError = string.Empty;
            LastConnectionSummary = $"Conectado em {_config.RemoteAddress}:{_config.Port}";
        }

        void OnDisconnected(ConnectionState previous)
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
                LastStatusError = SessionMessages.DescribeDenial(_auth.LastDenial, _auth.LastDenialKind.Value);
                LastConnectionSummary = "Conexao recusada pelo servidor";
            }
            else if (_wasConnected)
            {
                LastStatusError = SessionMessages.ConnectionLost(_config);
                LastConnectionSummary = "Desconectado (queda de sessao)";
            }
            else if (_sawConnecting || previous == ConnectionState.Connecting)
            {
                LastStatusError = ExplainRecentTransportError() ?? SessionMessages.ConnectFailed(_config);
                LastConnectionSummary = "Falha de conexao UDP";
            }

            _sawConnecting = false;
            _wasConnected = false;
        }

        string ConnectingSummary() => $"Conectando em {_config.RemoteAddress}:{_config.Port}...";

        string ExplainRecentTransportError()
        {
            for (int i = _recentTransportErrors.Count - 1; i >= 0; i--)
            {
                string message = _recentTransportErrors[i];
                if (message.IndexOf("AddressAlreadyInUse", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    message.IndexOf("already in use", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return SessionMessages.PortInUseOnThisDevice(_config.Port);
                }
            }
            return null;
        }

        void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            if (string.IsNullOrEmpty(condition)) return;
            if (_recentTransportErrors.Count >= MaxRememberedTransportErrors) _recentTransportErrors.RemoveAt(0);
            _recentTransportErrors.Add(condition);
        }

        // ---- shutdown -----------------------------------------------------------------------------------------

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
    }
}
