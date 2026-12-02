using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using PurrNet;
using PurrNet.Authentication;
using PurrNet.Transports;
using UnityEngine;

namespace CapsuleGame
{
    [RegisterNetworkType(typeof(AuthenticationRequest<LabAdmission>))]
    [RegisterNetworkType(typeof(LabDenial))]
    public sealed class LocalLabAuthenticator : AuthenticationBehaviour<LabAdmission, LabDenial>
    {
        UDPTransport _transport;
        NetworkManager _network;
        SessionAccessMode _accessMode = SessionAccessMode.Loopback;
        int _maxPlayers = ControllerContract.MaxPlayers;
        string _requiredTokenHash = string.Empty;
        string _clientTokenProof = string.Empty;

#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
        readonly HashSet<Connection> _diagnostics = new HashSet<Connection>();
        public IEnumerable<Connection> DiagnosticPeers => _diagnostics;
#endif

        void Awake()
        {
            _transport = GetComponent<UDPTransport>();
            _network = GetComponent<NetworkManager>();
        }

        public SessionAccessMode AccessMode => _accessMode;
        public int MaxPlayers => _maxPlayers;
        public bool RequiresToken => !string.IsNullOrEmpty(_requiredTokenHash);

        public void ConfigurePolicy(SessionAccessMode accessMode, int maxPlayers, string requiredTokenHash, string clientTokenProof)
        {
            _accessMode = accessMode;
            _maxPlayers = Mathf.Clamp(maxPlayers <= 0 ? ControllerContract.MaxPlayers : maxPlayers, 1, ControllerContract.MaxPlayers);
            _requiredTokenHash = requiredTokenHash ?? string.Empty;
            _clientTokenProof = clientTokenProof ?? string.Empty;
        }

        public static bool Permits(IPAddress address)
            => SessionEndpoint.IsLoopbackAddress(address);

        public static LabDenial EvaluateAdmission(
            in LabAdmission payload,
            IPAddress peerAddress,
            SessionAccessMode accessMode,
            string requiredTokenHash,
            int activePlayers,
            int maxPlayers)
        {
            LabDenial reason = payload.Check();
            if (reason != LabDenial.None) return reason;

            if (peerAddress == null) return LabDenial.LocalOnly;
            if (accessMode == SessionAccessMode.Loopback && !Permits(peerAddress)) return LabDenial.LocalOnly;

            if (!string.IsNullOrEmpty(requiredTokenHash) &&
                !SessionToken.FixedTimeEquals(requiredTokenHash, payload.tokenProof ?? string.Empty))
            {
                return LabDenial.InvalidToken;
            }

            int limit = Mathf.Clamp(maxPlayers <= 0 ? ControllerContract.MaxPlayers : maxPlayers, 1, ControllerContract.MaxPlayers);
            if (activePlayers >= limit) return LabDenial.ServerFull;

            return LabDenial.None;
        }

        public LabDenial? LastDenial { get; private set; }
        public DenialKind? LastDenialKind { get; private set; }

        protected override Task<AuthenticationRequest<LabAdmission>> GetClientPayload()
        {
            LastDenial = null;
            LastDenialKind = null;
            var payload = LabAdmission.Current;
            payload.tokenProof = string.IsNullOrEmpty(_clientTokenProof) ? string.Empty : _clientTokenProof;
#if CAPSULE_SMOKE_TESTS
            CapsuleSmokeAgent.ModifyAdmission(ref payload);
#endif
            return Task.FromResult(new AuthenticationRequest<LabAdmission>(payload));
        }

        protected override Task<AuthenticationResponse<LabDenial>> ValidateClientPayload(Connection connection, LabAdmission payload)
        {
            IPAddress peerAddress = null;
            if (_transport && _transport.peers.TryGetValue(connection, out var peer))
            {
                peerAddress = peer.Address;
            }
            int activePlayers = _network != null && _network.players != null ? _network.players.Count : 0;
            LabDenial reason = EvaluateAdmission(payload, peerAddress, _accessMode, _requiredTokenHash, activePlayers, _maxPlayers);
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (reason == LabDenial.None && payload.diagnostics == 1) _diagnostics.Add(connection);
#endif
            return Task.FromResult(reason == LabDenial.None
                ? AuthenticationResponse<LabDenial>.Accept()
                : AuthenticationResponse<LabDenial>.Deny(reason));
        }

        protected override void OnDeniedByServer(DenialKind kind, LabDenial? reason)
        {
            LastDenialKind = kind;
            LastDenial = reason;
        }

        protected override void UnAuthenticateClient(Connection connection)
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            _diagnostics.Remove(connection);
#endif
        }
    }
}
