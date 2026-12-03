using System;
using System.Globalization;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Modules;
using PurrNet.Prediction;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace CapsuleGame
{
    // Client presentation only. Gameplay mutations go through owner input.
    public sealed class SessionOverlay : MonoBehaviour
    {
        public NetworkManager network;
        public PredictionManager prediction;
#if UNITY_EDITOR || !UNITY_SERVER
        public VisualTreeAsset layout;
        public StyleSheet stylesheet;
        public PanelSettings panelSettings;
        GameObject _ui;
        PanelSettings _panel;
        VisualElement _root, _weapons, _toolbar, _drawer, _help, _target, _sessionModal;
        Label _connection, _equipped, _hint, _healthText, _manaText, _dashText, _shieldText, _feedback, _targetName, _targetValue;
        Label _playerDetail, _networkDetail, _collisionDetail, _targetEffects, _sessionStatus, _sessionError;
        ProgressBar _health, _mana, _shield, _cast, _targetHealth;
        DummyDamageNumbers _damageNumbers;
        DropdownField _abilityDropdown, _modifierDropdown;
        readonly System.Collections.Generic.List<AbilityDefinitionId> _abilityChoices = new System.Collections.Generic.List<AbilityDefinitionId>();
        readonly System.Collections.Generic.List<ModifierId> _modifierChoices = new System.Collections.Generic.List<ModifierId>();
        AbilityDefinitionId _shownDefinition;
        TextField _hostNameField, _hostPortField, _hostMaxPlayersField, _hostTokenField;
        TextField _joinAddressField, _joinPortField, _joinTokenField;
        Toggle _hostAllowInternetToggle;
        Button _volumes, _source, _freeze, _reconnectButton, _disconnectButton, _sessionButton;
        readonly RaycastHit[] _targetHits = new RaycastHit[32];
        CapsuleMotor _local;
        CapsuleInputReader _input;
        Camera _camera;
        LocalLabAuthenticator _auth;
        LabSessionBootstrap _bootstrap;
        bool _drawerOpen, _helpOpen, _sessionModalOpen, _targetShown, _autoCloseOnConnectPending;
        int _width, _height;
        float _refresh, _feedbackUntil, _smoothedFrameMs;
        double _pendingActionTime, _lastPredictedActionMs;
        uint _pendingActivations, _pendingJumps, _pendingDashes, _pendingRejections;
        bool _trackingAction;
        uint _rejections, _life;
        AbilityId _shownWeapon;
        ModifierId _shownModifier;
        string _notice = "";
        string _lastErrorShown = "";
        Func<Vector2, bool> _pointerGate;
        Func<bool> _keyboardGate;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
        CombatDebugView _debug;
#endif
        public VisualElement Root => _root;
        public bool HelpOpen => _helpOpen;
        public bool InspectorOpen => _drawerOpen;
        public bool SessionModalOpen => _sessionModalOpen;

        void OnEnable()
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (!layout || !stylesheet || !panelSettings)
            {
                Debug.LogError("Training HUD assets are missing.", this);
                return;
            }
            _panel = Instantiate(panelSettings); // View sizing must never mutate the authored asset.
            _ui = new GameObject("Local Training HUD");
            _ui.AddComponent<AbilityPresentation>();
            var document = _ui.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            document.visualTreeAsset = layout;
            _root = document.rootVisualElement.Q("hud");
            _root.styleSheets.Add(stylesheet);
            _drawerOpen = _helpOpen = _sessionModalOpen = _targetShown = _autoCloseOnConnectPending = false;
            _shownWeapon = AbilityId.None;
            _lastErrorShown = "";
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font) _root.style.unityFontDefinition = FontDefinition.FromFont(font);
            _damageNumbers = new DummyDamageNumbers(_root);
            _weapons = _root.Q("weapons");
            _toolbar = _root.Q("toolbar");
            _drawer = _root.Q("drawer");
            _help = _root.Q("help");
            _target = _root.Q("target");
            _sessionModal = _root.Q("session-modal");

            _abilityDropdown = _root.Q<DropdownField>("abilities");
            _modifierDropdown = _root.Q<DropdownField>("modifiers");
            _abilityChoices.Clear();
            var abilityNames = new System.Collections.Generic.List<string>();
            for (int i = 0; i < AbilityDefinitions.Count; i++)
            {
                var key = AbilityDefinitions.At(i);
                _abilityChoices.Add(key);
                abilityNames.Add(AbilityDefinitions.Get(key).name);
            }
            _abilityDropdown.choices = abilityNames;
            _abilityDropdown.RegisterValueChangedCallback(e =>
            {
                int index = _abilityDropdown.choices.IndexOf(e.newValue);
                if (_input && index >= 0) _input.RequestDefinition(_abilityChoices[index]);
            });
            _modifierDropdown.RegisterValueChangedCallback(e =>
            {
                int index = _modifierDropdown.choices.IndexOf(e.newValue);
                if (_input && index >= 0) _input.RequestModifier(_modifierChoices[index]);
            });

            _connection = L("connection");
            _equipped = L("equipped");
            _hint = L("action-hint");
            _healthText = L("health-label");
            _manaText = L("mana-label");
            _dashText = L("dash-label");
            _shieldText = L("shield-label");
            _feedback = L("feedback");
            _targetName = L("target-name");
            _targetValue = L("target-value");
            _playerDetail = L("player-detail");
            _networkDetail = L("network-detail");
            _collisionDetail = L("collision-detail");
            _targetEffects = L("target-effects");
            _sessionStatus = L("session-status");
            _sessionError = L("session-error");

            _health = _root.Q<ProgressBar>("health");
            _mana = _root.Q<ProgressBar>("mana");
            _shield = _root.Q<ProgressBar>("shield");
            _cast = _root.Q<ProgressBar>("cast-progress");
            _targetHealth = _root.Q<ProgressBar>("target-health");

            _sessionButton = Bind("session-button", () => ShowSessionModal(!_sessionModalOpen));
            Bind("inspector", () => ShowInspector(!_drawerOpen));
            Bind("close-drawer", () => ShowInspector(false));
            Bind("help-button", () => ShowHelp(!_helpOpen));
            Bind("close-help", () => ShowHelp(false));
            _volumes = Bind("volumes", ToggleVolumes);
            _source = Bind("source-button", CycleSource);
            _freeze = Bind("freeze-button", Freeze);
            Bind("older-button", Older);

            SetupSessionControls();

            foreach (var button in _root.Query<Button>().ToList()) button.focusable = false;
            foreach (var label in _root.Query<Label>().ToList()) label.pickingMode = PickingMode.Ignore;
            _pointerGate = BlocksPointer;
            _keyboardGate = () => _helpOpen || _sessionModalOpen || DropdownOpen || IsTextInputFocused() ||
                (Application.isFocused && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame);
            LabUiInput.PointerBlocker = _pointerGate;
            LabUiInput.KeyboardBlocker = _keyboardGate;
            _width = _height = 0;
            _refresh = 0;
            _auth = network ? network.GetComponent<LocalLabAuthenticator>() : null;
            _bootstrap = network ? network.GetComponent<LabSessionBootstrap>() : LabSessionBootstrap.Instance;
            PopulateSessionDefaults();

            if (_bootstrap && (_bootstrap.InteractiveMenuRequested || !string.IsNullOrEmpty(_bootstrap.LastStatusError)))
            {
                _autoCloseOnConnectPending = true;
                ShowSessionModal(true);
            }

#if !(UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS)
            _volumes.text = "Volumes unavailable";
            _volumes.SetEnabled(false);
            _source.SetEnabled(false);
            _freeze.SetEnabled(false);
            _root.Q<Button>("older-button").SetEnabled(false);
#endif
        }

        void SetupSessionControls()
        {
            if (_sessionModal == null) return;
            _hostNameField = _root.Q<TextField>("host-name");
            _hostPortField = _root.Q<TextField>("host-port");
            _hostMaxPlayersField = _root.Q<TextField>("host-max-players");
            _hostTokenField = _root.Q<TextField>("host-token");
            _hostAllowInternetToggle = _root.Q<Toggle>("host-allow-internet");
            _joinAddressField = _root.Q<TextField>("join-address");
            _joinPortField = _root.Q<TextField>("join-port");
            _joinTokenField = _root.Q<TextField>("join-token");

            if (_hostTokenField != null) _hostTokenField.isPasswordField = true;
            if (_joinTokenField != null) _joinTokenField.isPasswordField = true;

            Bind("close-session-modal", () => ShowSessionModal(false));
            Bind("start-host-button", OnStartHostClicked);
            Bind("start-local-lab-button", OnStartLocalLabClicked);
            Bind("start-join-button", OnStartJoinClicked);
            _reconnectButton = Bind("reconnect-button", OnReconnectClicked);
            _disconnectButton = Bind("disconnect-button", OnDisconnectClicked);
        }

        void PopulateSessionDefaults()
        {
            var cfg = _bootstrap ? _bootstrap.RuntimeConfig : null;
            if (cfg == null) return;
            if (_hostNameField != null) _hostNameField.value = cfg.SessionName;
            if (_hostPortField != null) _hostPortField.value = cfg.Port.ToString(CultureInfo.InvariantCulture);
            if (_hostMaxPlayersField != null) _hostMaxPlayersField.value = cfg.MaxPlayers.ToString(CultureInfo.InvariantCulture);
            if (_hostAllowInternetToggle != null) _hostAllowInternetToggle.value = cfg.AccessMode == SessionAccessMode.PrivateInternet || cfg
                .Role == SessionBootRole.InteractiveMenu;
            if (_joinAddressField != null) _joinAddressField.value = string.IsNullOrEmpty(cfg.RemoteAddress) ? "127.0.0.1" : cfg.RemoteAddress;
            if (_joinPortField != null) _joinPortField.value = cfg.Port.ToString(CultureInfo.InvariantCulture);
        }

        void OnStartHostClicked()
        {
            if (!_bootstrap) return;
            if (!SessionFormParser.TryParsePort(_hostPortField != null ? _hostPortField.value : "5000", out ushort port, out string portErr))
            {
                ShowSessionError(portErr);
                return;
            }
            if (!SessionFormParser.TryParseMaxPlayers(_hostMaxPlayersField != null ? _hostMaxPlayersField.value : "30", out int maxPlayers,
                out string maxPlayersError))
            {
                ShowSessionError(maxPlayersError);
                return;
            }

            string sessionName = _hostNameField != null ? _hostNameField.value : "CapsuleLab";
            string token = _hostTokenField != null ? _hostTokenField.value : "";
            bool allowInternet = _hostAllowInternetToggle != null && _hostAllowInternetToggle.value;
            _autoCloseOnConnectPending = true;
            if (!_bootstrap.StartHostSession(port, maxPlayers, sessionName, token, allowInternet, out string error))
            {
                _autoCloseOnConnectPending = false;
                ShowSessionError(error);
                return;
            }
            ShowSessionError("");
            _refresh = 0;
        }

        void OnStartLocalLabClicked()
        {
            if (!_bootstrap) return;
            _autoCloseOnConnectPending = true;
            if (!_bootstrap.StartLocalLabSession(out string error))
            {
                _autoCloseOnConnectPending = false;
                ShowSessionError(error);
                return;
            }
            ShowSessionError("");
            _refresh = 0;
        }

        void OnStartJoinClicked()
        {
            if (!_bootstrap) return;
            if (!SessionFormParser.TryParsePort(_joinPortField != null ? _joinPortField.value : "5000", out ushort port, out string portErr))
            {
                ShowSessionError(portErr);
                return;
            }
            string address = _joinAddressField != null ? _joinAddressField.value : "";
            string token = _joinTokenField != null ? _joinTokenField.value : "";
            float timeout = _bootstrap.RuntimeConfig != null ? _bootstrap.RuntimeConfig.TimeoutSeconds : SessionDefaults.TimeoutSeconds;
            _autoCloseOnConnectPending = true;
            if (!_bootstrap.StartClientSession(address, port, token, timeout, out string error))
            {
                _autoCloseOnConnectPending = false;
                ShowSessionError(error);
                return;
            }
            ShowSessionError("");
            _refresh = 0;
        }

        void OnReconnectClicked()
        {
            if (!_bootstrap) return;
            _autoCloseOnConnectPending = true;
            if (!_bootstrap.ReconnectLastSession(out string error))
            {
                _autoCloseOnConnectPending = false;
                ShowSessionError(error);
                return;
            }
            ShowSessionError("");
            _refresh = 0;
        }

        void OnDisconnectClicked()
        {
            if (!_bootstrap) return;
            _autoCloseOnConnectPending = false;
            _bootstrap.DisconnectSession(true);
            ShowSessionError("");
            _refresh = 0;
        }

        void ShowSessionError(string message)
        {
            if (_sessionError == null) return;
            bool has = !string.IsNullOrEmpty(message);
            _sessionError.text = has ? message : "";
            _sessionError.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
        }

        bool IsTextInputFocused() => _root != null && _root.focusController?.focusedElement is TextField;

        Label L(string name) => _root.Q<Label>(name);
        Button Bind(string name, Action action)
        {
            var button = _root.Q<Button>(name);
            if (button != null) button.clicked += action;
            return button;
        }
        static void Text(Label label, string value)
        {
            if (label != null && label.text != value) label.text = value;
        }
        static void Bar(ProgressBar bar, float value)
        {
            if (bar != null && Mathf.Abs(bar.value - value) > .02f) bar.value = value;
        }
        public static string Name(AbilityId id) => id == AbilityId.GroundBox ? "Ground Box" : id.ToString();
        bool DropdownOpen => _root?.panel?.visualTree.Q(className: "unity-base-dropdown") != null;

        bool BlocksPointer(Vector2 screen)
        {
            if (_root == null) return false;
            if (Application.isFocused && Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame && !IsTextInputFocused()) return true;
            if (_helpOpen || _sessionModalOpen || _root.panel == null || _root.layout.width < 1) return true;
            Vector2 point = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screen.x, Screen.height - screen.y));
            var picked = _root.panel.Pick(point);
            bool interactive = picked is Button || picked is DropdownField ||
                picked?.GetFirstAncestorOfType<Button>() != null || picked?.GetFirstAncestorOfType<DropdownField>() != null;
            return DropdownOpen || interactive || _weapons.worldBound.Contains(point) ||
                _toolbar.worldBound.Contains(point) || (_drawerOpen && _drawer.worldBound.Contains(point));
        }

        public void ShowInspector(bool show)
        {
            _drawerOpen = show;
            if (_drawer != null) _drawer.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _refresh = 0;
        }
        public void ShowHelp(bool show)
        {
            _helpOpen = show;
            if (_help != null) _help.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
        public void ShowSessionModal(bool show)
        {
            _sessionModalOpen = show;
            if (_sessionModal != null) _sessionModal.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _refresh = 0;
        }

        void Update()
        {
            if (_root == null) return;
            if (!_camera) _camera = GameCamera.Main;
            _damageNumbers.Update(_camera);
            if (_width != Screen.width || _height != Screen.height)
            {
                _width = Screen.width;
                _height = Screen.height;
                _panel.scale = Mathf.Clamp(Mathf.Min(Screen.width / 1280f, Screen.height / 720f), .8f, 1.4f);
                _root.EnableInClassList("compact", Screen.width / _panel.scale < 1040 || Screen.height / _panel.scale < 500);
                _root.EnableInClassList("tiny", Screen.height / _panel.scale < 430);
            }
            var k = Keyboard.current;
            bool typing = IsTextInputFocused();
            if (Application.isFocused && k != null)
            {
                if (!typing)
                {
                    if (k.f1Key.wasPressedThisFrame) ShowInspector(!_drawerOpen);
                    if (k.hKey.wasPressedThisFrame) ShowHelp(!_helpOpen);
                }
                if (k.escapeKey.wasPressedThisFrame)
                {
                    ShowHelp(false);
                    ShowInspector(false);
                    if (_sessionModalOpen && network && (network.isServer || network.isClient)) ShowSessionModal(false);
                }
            }
            if (_local != CapsuleMotor.Local)
            {
                _local = CapsuleMotor.Local;
                _input = _local ? _local.GetComponent<CapsuleInputReader>() : null;
                _rejections = _life = 0;
                _trackingAction = false;
                _lastPredictedActionMs = 0;
                _feedbackUntil = _refresh = 0;
                _targetShown = false;
                _target.style.display = DisplayStyle.None;
            }
            float dtMs = Time.unscaledDeltaTime * 1000f;
            _smoothedFrameMs = _smoothedFrameMs <= 0f ? dtMs : Mathf.Lerp(_smoothedFrameMs, dtMs, 0.1f);
            bool usable = _local && _local.Snapshot.combat.Alive;
            if (_weapons.enabledSelf != usable) _weapons.SetEnabled(usable);
            if (_local)
            {
                var motionState = _local.Snapshot;
                var state = motionState.combat;
                UpdateActionLatencySample(motionState, state);
                UpdateCast(state);
                if (state.equipped != _shownWeapon)
                {
                    _shownWeapon = state.equipped;
                    _refresh = 0;
                }
                if (state.equippedDefinition != _shownDefinition)
                {
                    _shownDefinition = state.equippedDefinition;
                    _refresh = 0;
                }
                if (state.selectedModifier != _shownModifier)
                {
                    _shownModifier = state.selectedModifier;
                    _refresh = 0;
                }
            }
            if (Time.unscaledTime < _refresh) return;
            _refresh = Time.unscaledTime + .1f;
            Refresh();
        }

        void Refresh()
        {
            if (!_bootstrap && network) _bootstrap = network.GetComponent<LabSessionBootstrap>();

            bool connected = network && (network.isServer || network.isClient);
            if (connected && _autoCloseOnConnectPending)
            {
                _autoCloseOnConnectPending = false;
                if (_sessionModalOpen) ShowSessionModal(false);
            }

            string bootstrapError = _bootstrap ? _bootstrap.LastStatusError : "";
            if (!string.IsNullOrEmpty(bootstrapError) && bootstrapError != _lastErrorShown)
            {
                _lastErrorShown = bootstrapError;
                _autoCloseOnConnectPending = false;
                ShowSessionModal(true);
            }
            else if (string.IsNullOrEmpty(bootstrapError))
            {
                _lastErrorShown = "";
            }

            string connectionSummary = SessionStatusText.ConnectionSummary(network, _bootstrap, _auth, bootstrapError);
            Text(_connection, connectionSummary);
            if (_sessionStatus != null) Text(_sessionStatus, SessionStatusText.Detailed(network, _bootstrap));
            ShowSessionError(!string.IsNullOrEmpty(bootstrapError) ? bootstrapError : (_auth && _auth.LastDenialKind.HasValue ? SessionMessages
                .DescribeDenial(_auth.LastDenial, _auth.LastDenialKind.Value) : ""));
            if (_reconnectButton != null) _reconnectButton.SetEnabled(_bootstrap && _bootstrap.CanReconnect);
            if (_disconnectButton != null) _disconnectButton.SetEnabled(network && (network.isServer || network.isClient || network
                .clientState == ConnectionState.Connecting));
            if (_sessionButton != null) _sessionButton.text = connected ? "Sessão · Online" : "Sessão";

            if (!_local)
            {
                Text(_equipped, "Waiting for your player");
                Text(_healthText, "Health —");
                Text(_manaText, "Mana —");
                Text(_shieldText, "Shield —");
                Bar(_health, 0);
                Bar(_mana, 0);
                Bar(_shield, 0);
                Bar(_cast, 0);
                _target.style.display = DisplayStyle.None;
                return;
            }
            var motion = _local.Snapshot;
            var s = motion.combat;
            ulong tick = _local.predictionManager.localTick;
            Text(_connection, $"Player {_local.owner} | " + connectionSummary);
            var definition = AbilityDefinitions.Get(s.equipped, s.equippedDefinition);
            var spec = definition.spec;
            Text(_equipped, definition.name.ToUpperInvariant() + " | EQUIPPED");
            ulong deadline = s.cooldowns.Get(s.equipped);
            float remaining = deadline > tick ? (deadline - tick) / 60f : 0;
            string status = tick < s.stunUntil ? " | Stunned" : CombatContract.Spell(s.equipped) && tick < s.silenceUntil ? " | Silenced" :
                remaining > 0 ? $" | cooldown {remaining:0.0}s" : s.mana < spec.cost ? " | Low mana" : "";
            Text(_hint, (s.equipped == AbilityId.Channel ? "Hold LMB | channel" : definition.charged ? "Hold / release LMB | charge" :
                $"LMB | press | {spec.cost} mana") + status);
            Text(_healthText, $"Health {s.health} / 100");
            Text(_manaText, $"Mana {s.mana} / 100");
            Bar(_health, s.health);
            Bar(_mana, s.mana);
            Text(_dashText, motion.cooldown > 0 ? $"Ctrl | Dash {motion.cooldown:0.0}s" : "Ctrl | Dash ready");
            int abilityIndex = _abilityChoices.IndexOf(AbilityDefinitions.Canonical(s.equipped, s.equippedDefinition));
            _abilityDropdown.SetValueWithoutNotify(abilityIndex >= 0 ? _abilityDropdown.choices[abilityIndex] : definition.name);
            RefreshModifiers(definition, s.selectedModifier);
            Text(_shieldText, $"Shield {s.shield} / {CombatContract.Shield}");
            Bar(_shield, s.shield);
            if (_life != s.life)
            {
                _life = s.life;
                _rejections = s.rejections;
                _feedbackUntil = 0;
            }
            if (s.rejections > _rejections)
            {
                _notice = CombatFailureText.Describe(s.lastFailure);
                _feedbackUntil = Time.unscaledTime + 1.5f;
            }
            _rejections = s.rejections;
            Text(_feedback, !s.Alive ? "Defeated | respawning..." : Time.unscaledTime < _feedbackUntil ? _notice : s.phase != CastPhase.Ready ?
                $"{AbilityDefinitions.Get(s.ability, s.definition).name} | {s.phase}" : "Choose Abilities and Modifiers above | aim at the floor, then LMB");
            RefreshTarget();
            if (!_drawerOpen) return;
            Text(_playerDetail,
                $"Owner {_local.owner} | life {s.life}\nEquipped {Name(s.equipped)} | {s.ability}/{s.phase}\nHP {s.health} | mana {s.mana} | shield {s.shield}\nSpeed {_local.HorizontalSpeed:0.0} | {(motion.grounded ? "Grounded" : motion.sliding ? "Sliding" : "Airborne")}\nCasts {s.activations} | hits {s.hits}\nTraining: player attacks pass through players.");
            var pm = _local.predictionManager;
            double rtt = network && network.TryGetModule<TickManager>(out var ticks, false) ? ticks.rtt * 1000 : 0;
            ulong verifiedTick = pm ? pm.verifiedServerTick : 0;
            ulong leadTicks = tick >= verifiedTick ? tick - verifiedTick : 0;
            double verifiedConfirmMs = leadTicks * (1000.0 / ControllerContract.TickRate);
            var cfg = _bootstrap ? _bootstrap.RuntimeConfig : null;
            string modeLabel = cfg != null ? cfg.AccessMode.ToString() : "Loopback";
            double managedMiB = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
            double nativeMiB = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024.0 * 1024.0);
            string pipelineLine = "";
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            var pipe = InputPipelineJournal.Snapshot();
            pipelineLine = pipe.enabled
                ? $"\nPipeline O0-O9: {pipe.records}/{pipe.capacity} | drop {pipe.dropped} | faults {pipe.faults}"
                : "\nPipeline O0-O9: inativo (passe -capsuleInputTrace 1)";
#endif
            Text(_networkDetail,
                $"CapsuleLab {ControllerContract.Release} | proto {ControllerContract.Protocol} | {Application.platform} | {modeLabel}\n" +
                $"Tick {tick} (verified {verifiedTick}) | {ControllerContract.TickRate} Hz | Frame {_smoothedFrameMs:0.1} ms\n" +
                $"RTT transporte (ping): {rtt:0.0} ms\n" +
                $"Acao -> predicao local: {_lastPredictedActionMs:0.1} ms | janela verificada: ~{verifiedConfirmMs:0.0} ms\n" +
                $"Starvation jumps: {(pm ? pm.starvationJumpsTotal : 0)} | Clock skip/rec: {(pm ? pm.inputClockSkippedTicksTotal : 0)}/{(pm ? pm.inputClockRecoveredTicksTotal : 0)}\n" +
                $"MinLead snaps/pauses: {(pm ? pm.minLeadSnapsTotal : 0)}/{(pm ? pm.leadPausesTotal : 0)} | Rejeitados: {s.rejections} ({s.lastFailure})\n" +
                $"Mem processo (managed/native): {managedMiB:0.1}/{nativeMiB:0.1} MiB | Piso RAM S4-a: 768 MiB" +
                pipelineLine +
                "\nPrediction for local input; server verifies effects. RTT != acao->resultado visivel.");
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (!_debug) _debug = FindAnyObjectByType<CombatDebugView>();
            Text(_collisionDetail, _debug ? _debug.Describe() : "Waiting for collision capture.");
            _volumes.text = _debug && _debug.Visible ? "Volumes ON" : "Volumes OFF";
            _freeze.text = _debug && _debug.Frozen ? "F3 | Unfreeze" : "F3 | Freeze";
            _source.text = _debug ? "F2 | " + _debug.SourceLabel : "F2 | Sources";
#else
            Text(_collisionDetail, "Collision capture is unavailable in this session.");
#endif
        }

        void UpdateActionLatencySample(in CapsuleMotor.MoveState motion, in CombatState s)
        {
            if (_trackingAction)
            {
                if (s.activations > _pendingActivations || motion.jumpActivations > _pendingJumps ||
                    motion.dashActivations > _pendingDashes || s.rejections > _pendingRejections)
                {
                    _lastPredictedActionMs = (Time.realtimeSinceStartupAsDouble - _pendingActionTime) * 1000.0;
                    _trackingAction = false;
                }
                else if (Time.realtimeSinceStartupAsDouble - _pendingActionTime > 1.0)
                {
                    _trackingAction = false;
                }
            }

            if (Application.isFocused && !LabUiInput.KeyboardBlocked && !_helpOpen && !_sessionModalOpen)
            {
                var m = Mouse.current;
                var k = Keyboard.current;
                bool mouseAction = m != null && m.leftButton.wasPressedThisFrame && !BlocksPointer(m.position.ReadValue());
                bool keyAction = k != null && (k.spaceKey.wasPressedThisFrame || k.leftCtrlKey.wasPressedThisFrame);
                if (mouseAction || keyAction)
                {
                    _pendingActionTime = Time.realtimeSinceStartupAsDouble;
                    _pendingActivations = s.activations;
                    _pendingJumps = motion.jumpActivations;
                    _pendingDashes = motion.dashActivations;
                    _pendingRejections = s.rejections;
                    _trackingAction = true;
                }
            }
        }

        void RefreshModifiers(AbilityDefinition definition, ModifierId selected)
        {
            var choices = new System.Collections.Generic.List<ModifierId>();
            var names = new System.Collections.Generic.List<string>();
            for (int i = 0; i < CombatContract.ModifierCount; i++)
            {
                if (!definition.Allows((ModifierId)i)) continue;
                choices.Add((ModifierId)i);
                names.Add(i == 0 ? "None" : i == 1 ? "Slow 50% / 3s" : i == 2 ? "Stun / 1s" : i == 3 ? "Silence / 2s" : i == 4 ? "Damage over time / 3s" :
                    "Bind / Snare / 2s");
            }
            bool changed = choices.Count != _modifierChoices.Count;
            for (int i = 0; !changed && i < choices.Count; i++) changed = choices[i] != _modifierChoices[i];
            if (changed)
            {
                _modifierChoices.Clear();
                _modifierChoices.AddRange(choices);
                _modifierDropdown.choices = names;
            }
            int index = _modifierChoices.IndexOf(selected);
            _modifierDropdown.SetValueWithoutNotify(index >= 0 ? names[index] : "None");
        }

        void UpdateCast(in CombatState s)
        {
            float value = 0;
            ulong tick = _local.predictionManager.localTick;
            if (s.phase == CastPhase.Charging) value = Mathf.Clamp01((tick >= s.startTick ? tick - s.startTick : 0) / (float)CombatContract.MaxChargeTicks);
            else if (s.phase == CastPhase.Channel)
            {
                var d = AbilityDefinitions.Get(s.ability, s.definition);
                int duration = d.spec.duration + (d.Area == AreaMode.Sustained ? d.spec.windup + d.warningTicks : 0);
                value = 1 - Mathf.Clamp01((tick >= s.startTick ? tick - s.startTick : 0) / (float)duration);
            }
            else if (s.phase != CastPhase.Ready && CombatContract.Known(s.ability))
            {
                var spec = AbilityDefinitions.Get(s.ability, s.definition).spec;
                int duration = s.phase == CastPhase.Windup ? spec.windup : s.phase == CastPhase.Active ? spec.active : s.ability == AbilityId.Channel ? 6 : spec
                    .recovery;
                value = 1 - Mathf.Clamp01((s.phaseUntil > tick ? s.phaseUntil - tick : 0) / (float)Mathf.Max(1, duration));
            }
            Bar(_cast, value * 100);
        }

        void RefreshTarget()
        {
            var actor = AimedTarget();
            var verified = actor ? actor.VerifiedTargetState : null;
            bool show = verified.HasValue && verified.Value.initialized;
            if (_targetShown != show)
            {
                _targetShown = show;
                _target.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!show) return;
            int health = verified.Value.health;
            Text(_targetName, actor.name.Replace("(Clone)", ""));
            Bar(_targetHealth, health);
            Text(_targetValue, $"{health} / 100 | verified health");
            var state = verified.Value;
            ulong tick = actor.Manager.verifiedServerTick;
            Text(_targetEffects, Status("Slow", state.slowUntil, tick) + Status("Stun", state.stunUntil, tick) + Status("Silence", state.silenceUntil,
                tick) + Status("DoT", state.dotUntil, tick) + Status("Bind", state.bindUntil, tick));
        }

        static string Status(string name, ulong until, ulong tick) => until > tick ? $"{name} {(until - tick) / 60f:0.0}s  " : "";

        CombatActor AimedTarget()
        {
            var mouse = Mouse.current;
            if (mouse == null || BlocksPointer(mouse.position.ReadValue())) return null;
            if (!_camera) _camera = GameCamera.Main;
            if (!_camera) return null;
            int count = Physics.RaycastNonAlloc(_camera.ScreenPointToRay(mouse.position.ReadValue()), _targetHits, 200, CombatContract.HitMask,
                QueryTriggerInteraction.Collide);
            if (count == 0 || count == _targetHits.Length) return null;
            float distance = float.MaxValue;
            Hurtbox closest = null;
            for (int i = 0; i < count; i++)
            {
                var hit = _targetHits[i];
                var box = hit.collider.GetComponent<Hurtbox>();
                if (box && (!box.Actor || box.Actor.IsPlayer)) continue;
                if (hit.distance < distance)
                {
                    distance = hit.distance;
                    closest = box;
                }
            }
            return closest ? closest.Actor : null;
        }

        void ToggleVolumes()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (!_debug) _debug = FindAnyObjectByType<CombatDebugView>();
            if (_debug)
            {
                _debug.Visible = !_debug.Visible;
                _volumes.text = _debug.Visible ? "Volumes ON" : "Volumes OFF";
            }
#endif
        }

        void CycleSource()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (_debug) _debug.CycleSource();
            _refresh = 0;
#endif
        }

        void Freeze()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (_debug) _debug.ToggleFreeze();
            _refresh = 0;
#endif
        }

        void Older()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (_debug) _debug.Older();
            _refresh = 0;
#endif
        }

        void OnDisable()
        {
            if (LabUiInput.PointerBlocker == _pointerGate) LabUiInput.PointerBlocker = null;
            if (LabUiInput.KeyboardBlocker == _keyboardGate) LabUiInput.KeyboardBlocker = null;
            if (_ui) Destroy(_ui);
            if (_panel) Destroy(_panel);
            _ui = null;
            _panel = null;
            _root = null;
            _local = null;
            _input = null;
            _damageNumbers = null;
        }
#endif
    }
}
