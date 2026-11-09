using System.Net;
using System.Threading.Tasks;
using PurrNet;
using PurrNet.Authentication;
using PurrNet.Transports;
using System.Collections.Generic;

namespace CapsuleGame
{
    // Loopback-only development admission; public sessions need a ticket/account service.
    [RegisterNetworkType(typeof(AuthenticationRequest<LabAdmission>))]
    [RegisterNetworkType(typeof(LabDenial))]
    public sealed class LocalLabAuthenticator : AuthenticationBehaviour<LabAdmission, LabDenial>
    {
        UDPTransport _transport;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
        readonly HashSet<Connection> _diagnostics=new HashSet<Connection>();
        public IEnumerable<Connection> DiagnosticPeers=>_diagnostics;
#endif
        void Awake() => _transport = GetComponent<UDPTransport>();
        public static bool Permits(IPAddress address)
            => address != null && IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);
        public LabDenial? LastDenial { get; private set; }
        public DenialKind? LastDenialKind { get; private set; }
        protected override Task<AuthenticationRequest<LabAdmission>> GetClientPayload()
        {
            LastDenial = null; LastDenialKind = null;
            var payload = LabAdmission.Current;
#if CAPSULE_SMOKE_TESTS
            CapsuleSmokeAgent.ModifyAdmission(ref payload);
#endif
            return Task.FromResult(new AuthenticationRequest<LabAdmission>(payload));
        }
        protected override Task<AuthenticationResponse<LabDenial>> ValidateClientPayload(Connection connection, LabAdmission payload)
        {
            LabDenial reason = payload.Check();
            if (!_transport || !_transport.peers.TryGetValue(connection, out var peer) || !Permits(peer.Address)) reason = LabDenial.LocalOnly;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if(reason==LabDenial.None&&payload.diagnostics==1)_diagnostics.Add(connection);
#endif
            return Task.FromResult(reason == LabDenial.None ? AuthenticationResponse<LabDenial>.Accept() : AuthenticationResponse<LabDenial>.Deny(reason));
        }
        protected override void OnDeniedByServer(DenialKind kind, LabDenial? reason)
        { LastDenialKind = kind; LastDenial = reason; }
        protected override void UnAuthenticateClient(Connection connection)
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            _diagnostics.Remove(connection);
#endif
        }
    }
}
