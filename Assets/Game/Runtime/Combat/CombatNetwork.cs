using System.Collections.Generic;
using PurrNet;
using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // What the combat simulation needs from the network. The match uses PurrNet (PurrNetCombatNetwork below);
    // the golden harness installs a scripted implementation, so the same simulation code runs without a server.
    public interface ICombatNetwork
    {
        bool IsServer { get; }
        bool IsVerified { get; }
        // A server or a client is running. Catalogue changes are refused while this is true.
        bool IsRunning { get; }
        ulong LocalTickInContext { get; }
        double LagCompensationTick(PlayerID? player, ulong tick);
        bool TryResolveHistory(double predictionTick, out double colliderTick);
        bool TryHistoricalCollider(double predictionTick, Collider collider, out HistoricalCollider sample, out double colliderTick);
        int RaycastHistory(double predictionTick, Ray ray, RaycastHit[] hits, float length, int mask);
        T Spawn<T>(GameObject prefab, Vector3 position, Quaternion rotation, PlayerID? owner) where T : Component;
        void Delete(PredictedIdentity identity);
    }

    // A collider's pose at a historical tick, as the rollback module reports it.
    public struct HistoricalCollider
    {
        public bool enabled;
        public Vector3 position, scale;
        public Quaternion rotation;
    }

    public static class CombatNetwork
    {
        // Test seam. The golden harness installs a scripted network here and clears it afterwards; the match never sets it.
        public static ICombatNetwork Override;

        static readonly Dictionary<PredictionManager, ICombatNetwork> Wrappers = new Dictionary<PredictionManager, ICombatNetwork>();

        // One wrapper per prediction manager, so "same network" is reference equality.
        public static ICombatNetwork For(PredictedIdentity identity)
        {
            if (Override != null) return Override;
            var manager = identity ? identity.predictionManager : null;
            if (!manager) return null;
            if (!Wrappers.TryGetValue(manager, out var network))
            {
                network = new PurrNetCombatNetwork(manager);
                Wrappers.Add(manager, network);
            }
            return network;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry()
        {
            Override = null;
            Wrappers.Clear();
        }

        sealed class PurrNetCombatNetwork : ICombatNetwork
        {
            readonly PredictionManager _manager;

            public PurrNetCombatNetwork(PredictionManager manager) => _manager = manager;
            public bool IsServer => _manager.isServer;
            public bool IsVerified => _manager.isVerified;
            public bool IsRunning => _manager.networkManager && (_manager.networkManager.isServer || _manager.networkManager.isClient);
            public ulong LocalTickInContext => _manager.localTickInContext;
            public double LagCompensationTick(PlayerID? player, ulong tick) => _manager.GetLagCompensationTick(player, tick);

            public bool TryResolveHistory(double predictionTick, out double colliderTick) =>
                _manager.lagCompensation.TryResolve(predictionTick, out _, out colliderTick);

            public bool TryHistoricalCollider(double predictionTick, Collider collider, out HistoricalCollider sample, out double colliderTick)
            {
                sample = default;
                if (!_manager.lagCompensation.TryResolve(predictionTick, out var module, out colliderTick) ||
                    !module.TryGetColliderState(colliderTick, collider, out var state))
                    return false;
                sample = new HistoricalCollider { enabled = state.enabled, position = state.position, rotation = state.rotation, scale = state.scale };
                return true;
            }

            public int RaycastHistory(double predictionTick, Ray ray, RaycastHit[] hits, float length, int mask) =>
                _manager.lagCompensation.Raycast(predictionTick, ray, hits, length, mask, QueryTriggerInteraction.Collide);

            public T Spawn<T>(GameObject prefab, Vector3 position, Quaternion rotation, PlayerID? owner) where T : Component
            {
                var created = _manager.hierarchy.Create(prefab, position, rotation, owner);
                return created.HasValue && created.Value.TryGetComponent(_manager, out T component) ? component : null;
            }

            public void Delete(PredictedIdentity identity) => _manager.hierarchy.Delete(identity);
        }
    }
}
