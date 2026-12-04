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
                Remember(SessionStartKind.Client, hostInput, port, rawToken, !SessionEndpoint.IsLoopbackHost(hostInput));
                _remembered.TimeoutSeconds = timeoutSeconds;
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
    }
}
