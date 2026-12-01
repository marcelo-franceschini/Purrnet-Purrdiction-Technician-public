using UnityEngine;

namespace CapsuleGame
{
    [DefaultExecutionOrder(-1100)]
    public sealed class LabSessionBootstrap : MonoBehaviour
    {
#if !UNITY_SERVER
        [SerializeField] int clientFrameRate = 120;
#endif
        void Awake()
        {
            Application.runInBackground = true;
#if UNITY_SERVER
            Application.targetFrameRate = ControllerContract.TickRate;
            foreach (var camera in FindObjectsByType<Camera>()) camera.gameObject.SetActive(false);
            var overlay = GetComponent<SessionOverlay>();
            if (overlay) overlay.enabled = false;
#else
            Application.targetFrameRate = clientFrameRate;
#endif
            int players = LayerMask.NameToLayer("Player");
            if (players < 0) throw new System.InvalidOperationException("Player layer is required.");
            Physics.IgnoreLayerCollision(players, players, true);
            int hurt=LayerMask.NameToLayer("Hurtbox");
            if(hurt!=Combat.CombatContract.HurtboxLayer)throw new System.InvalidOperationException("Hurtbox must occupy the contracted layer 9.");
            Physics.IgnoreLayerCollision(players,hurt,true);Physics.IgnoreLayerCollision(hurt,hurt,true);
#if LAB_CAPACITY_100
            // Capacity-ramp variant: the authored transport admits 30; raise it before the server starts.
            var udp = FindAnyObjectByType<PurrNet.Transports.UDPTransport>();
            if (udp) udp.maxConnections = ControllerContract.MaxPlayers;
#endif
        }
    }
}
