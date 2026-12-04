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
    public sealed partial class LabSessionBootstrap : MonoBehaviour
    {
        const int MaxRememberedTransportErrors = 8;
        const float MinTimeoutSeconds = 3f;
        const float MaxTimeoutSeconds = 60f;
        const float ConnectTimeoutGraceSeconds = 1.5f;

        // Serialized in every build so the editor and the player agree on the layout the scene was saved with.
        [SerializeField] int clientFrameRate = 120;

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
