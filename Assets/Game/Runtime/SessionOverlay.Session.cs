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
    public sealed partial class SessionOverlay
    {
#if UNITY_EDITOR || !UNITY_SERVER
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
#endif
    }
}
