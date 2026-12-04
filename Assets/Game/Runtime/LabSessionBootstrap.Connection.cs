using System;
using System.Collections.Generic;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace CapsuleGame
{
    public sealed partial class LabSessionBootstrap
    {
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
    }
}
