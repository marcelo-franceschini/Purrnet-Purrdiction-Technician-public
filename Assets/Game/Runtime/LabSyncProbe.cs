#if CAPSULE_SMOKE_TESTS && !UNITY_SERVER
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace CapsuleGame
{
    // Side task (December 1, 2026): client half of the sync probe (-labSyncProbe 1, smoke builds only).
    // Every rendered frame, after all view updates, records the world position of the tracked remote
    // pawn's Graphics child (the pose the player sees) on CLOCK_MONOTONIC. The tracked pawn is the
    // unowned pawn (server bot) with the lowest actor id, the same one the server traces.
    // Scripts/Linux/tests/sync_delay.py fits the time shift between this trace and the server's.
    [DefaultExecutionOrder(10000)]
    public sealed class LabSyncProbe : MonoBehaviour
    {
        readonly StringBuilder _trace = new StringBuilder(1 << 20);
        int _rows;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            if (CapsuleSmokeAgent.Argument("-labSyncProbe") != "1") return;
            var go = new GameObject("Lab sync probe");
            DontDestroyOnLoad(go);
            go.AddComponent<LabSyncProbe>();
        }

        void LateUpdate()
        {
            if (_rows > 400000) return;
            CapsuleMotor best = null;
            uint bestId = uint.MaxValue;
            foreach (var actor in Combat.CombatActor.Actors)
            {
                if (!actor) continue;
                var motor = actor.GetComponent<CapsuleMotor>();
                if (!motor || motor.owner != null || actor.ObjectId == 0 || actor.ObjectId >= bestId) continue;
                best = motor;
                bestId = actor.ObjectId;
            }
            if (!best) return;
            var graphics = best.transform.Find("Graphics");
            var p = (graphics ? graphics : best.transform).position;
            _trace.Append(Combat.SmokeMonotonicClock.Timestamp()).Append(',').Append(bestId).Append(',')
                .Append(p.x.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(p.z.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            _rows++;
        }

        void OnApplicationQuit()
        {
            var dir = CapsuleSmokeAgent.Argument("-capsuleReports");
            var role = CapsuleSmokeAgent.Argument("-capsuleSmoke") ?? "client";
            if (_rows > 0 && dir != null)
                File.WriteAllText(Path.Combine(dir, role + ".sync-trace.csv"), "clockNs,actor,x,z\n" + _trace);
        }
    }
}
#endif
