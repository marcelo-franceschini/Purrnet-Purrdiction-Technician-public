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
    public sealed partial class SessionOverlay : MonoBehaviour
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
