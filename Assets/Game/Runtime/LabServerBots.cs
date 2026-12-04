#if CAPSULE_SMOKE_TESTS
using System;
using System.Collections.Generic;
using System.Reflection;
using PurrNet;
using PurrNet.Prediction;
using Unity.Entities;
using UnityEngine;

namespace CapsuleGame
{
    // Side task (December 1, 2026): server-driven bot pawns for the Linux capacity ramp.
    // Smoke builds only. The dedicated server started with -labServerBots N creates N unowned player
    // pawns in a grid around the shared spawn. CapsuleMotor.GetFinalInput gives each bot a square lap
    // (2 s per side, phase by actor id), so the server simulates and replicates them like players and
    // clients show them like remote players (unowned = ServerRelay under PredictedIfOwned).
    // What bots do NOT exercise: separate connections, client input upload, per-client ack/replay
    // work on the bot's own machine, and combat casting.
    public sealed class LabServerBots : MonoBehaviour
    {
        public static int Requested { get; private set; }
        public static int Created { get; private set; }
        const float Spacing = 1.2f;
        static World _steeringWorld;
        static LabBotSteeringSystem _steeringSystem;
        static readonly Dictionary<uint, Entity> SteeringEntities = new Dictionary<uint, Entity>();
        static ulong _steeringTick;
        static bool _steeringTickSet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            DisposeSteering();
            Requested = Created = 0;
            _tracked = uint.MaxValue;
            _traceRows = 0;
#if UNITY_SERVER
            int.TryParse(CapsuleSmokeAgent.Argument("-labServerBots"), out var n);
            Requested = Mathf.Clamp(n, 0, 200);
            if (Requested == 0) return;
            var go = new GameObject("Lab server bots");
            DontDestroyOnLoad(go);
            go.AddComponent<LabServerBots>();
#endif
        }

        public static bool IsBot(CapsuleMotor motor) => Created > 0 && motor && motor.owner == null &&
            motor.predictionManager && motor.predictionManager.isServer;

        // Sync probe (-labSyncProbe 1): the authoritative pose of the tracked bot (lowest actor id) at the
        // start of each server tick, on CLOCK_MONOTONIC, for Scripts/Linux/tests/sync_delay.py.
        static readonly System.Text.StringBuilder Trace = new System.Text.StringBuilder(1 << 20);
        static uint _tracked = uint.MaxValue;
        static int _traceRows;
        public static void Observe(CapsuleMotor motor, ulong tick, uint actorId)
        {
            if (CapsuleSmokeAgent.Argument("-labSyncProbe") != "1" || _traceRows > 200000) return;
            if (actorId < _tracked)
            {
                _tracked = actorId;
                Trace.Clear();
                _traceRows = 0;
            }
            if (actorId != _tracked) return;
            var p = motor.transform.position;
            Trace.Append(Combat.SmokeMonotonicClock.Timestamp()).Append(',').Append(tick).Append(',').Append(actorId).Append(',')
                .Append(p.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                .Append(p.z.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            _traceRows++;
        }
        void OnApplicationQuit()
        {
            var dir = CapsuleSmokeAgent.Argument("-capsuleReports");
            if (_traceRows > 0 && dir != null)
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "server.sync-trace.csv"), "clockNs,tick,actor,x,z\n" + Trace);
            DisposeSteering();
        }
        public static void Drive(ulong tick, uint actorId, ref CapsuleMotor.MoveInput input)
        {
            if (_steeringWorld == null || !_steeringWorld.IsCreated)
            {
                _steeringWorld = new World("Lab server bot steering");
                _steeringSystem = _steeringWorld.GetOrCreateSystemManaged<LabBotSteeringSystem>();
                SteeringEntities.Clear();
                _steeringTickSet = false;
            }
            var manager = _steeringWorld.EntityManager;
            bool added = !SteeringEntities.TryGetValue(actorId, out var entity) || !manager.Exists(entity);
            if (added)
            {
                entity = manager.CreateEntity(typeof(LabBotSteering));
                manager.SetComponentData(entity, new LabBotSteering { ActorId = actorId });
                SteeringEntities[actorId] = entity;
            }
            if (added || !_steeringTickSet || _steeringTick != tick)
            {
                _steeringSystem.Tick = tick;
                _steeringSystem.Update();
                _steeringTick = tick;
                _steeringTickSet = true;
            }
            input.hasSample = true;
            input.move = manager.GetComponentData<LabBotSteering>(entity).Move;
            input.run = false;
        }

        static void DisposeSteering()
        {
            if (_steeringWorld != null && _steeringWorld.IsCreated) _steeringWorld.Dispose();
            _steeringWorld = null;
            _steeringSystem = null;
            SteeringEntities.Clear();
            _steeringTickSet = false;
        }

        void Update()
        {
            if (Created > 0) return;
            var network = NetworkManager.main;
            if (!network || !network.isServer) return;
            var spawner = FindAnyObjectByType<PredictedPlayerSpawner>();
            if (!spawner || !spawner.predictionManager || !spawner.predictionManager.isSpawned) return;
            var hierarchy = spawner.predictionManager.hierarchy;
            if (!hierarchy) return;
            var points = typeof(PredictedPlayerSpawner).GetField("spawnPoints", BindingFlags.NonPublic | BindingFlags.Instance)
                ?.GetValue(spawner) as List<Transform>;
            Vector3 origin = points != null && points.Count > 0 && points[0] ? points[0].position : Vector3.zero;
            int side = Mathf.CeilToInt(Mathf.Sqrt(Requested));
            int made = 0;
            for (int i = 0; i < Requested; i++)
            {
                var offset = new Vector3((i % side - (side - 1) * .5f) * Spacing, 0, -(i / side) * Spacing);
                var id = hierarchy.Create(spawner.playerPrefab, origin + offset, Quaternion.identity);
                if (id.HasValue) made++;
            }
            Created = Math.Max(made, 1);
            Debug.Log($"LAB SERVER BOTS created {made} of {Requested} at {origin}");
        }
    }
}
#endif
