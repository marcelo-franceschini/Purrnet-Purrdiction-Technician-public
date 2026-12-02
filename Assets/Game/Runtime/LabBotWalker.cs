#if !UNITY_SERVER
using System;
using PurrNet;
using UnityEngine;

namespace CapsuleGame
{
    // Owner practice bot for the Linux launcher (December 1, 2026). Off unless the client
    // starts with -labBot. It walks a square lap forever through the normal owner input path,
    // so the server validates it like any player. It quits when the server goes away.
    public sealed class LabBotWalker : MonoBehaviour
    {
        const float LegSeconds = 2f;
        static readonly Vector2[] Legs = { Vector2.right, Vector2.up, Vector2.left, Vector2.down };
        static bool _enabled;
        static double _start = -1;
        bool _joined;
        float _nextReport;

        public static bool Enabled => _enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            _start = -1;
            _enabled = Array.IndexOf(Environment.GetCommandLineArgs(), "-labBot") >= 0;
            if (!_enabled) return;
            var bot = new GameObject("Lab bot walker").AddComponent<LabBotWalker>();
            DontDestroyOnLoad(bot.gameObject);
        }

        public static bool TryRead(ref CapsuleMotor.MoveInput input)
        {
            if (!_enabled) return false;
            double now = Time.realtimeSinceStartupAsDouble;
            if (_start < 0) _start = now;
            int leg = (int)((now - _start) / LegSeconds) % Legs.Length;
            input.hasSample = true;
            input.move = Legs[leg];
            input.run = false;
            return true;
        }

        void Update()
        {
            var network = NetworkManager.main;
            if (!network) return;
            if (network.isClient)
            {
                _joined = true;
                var pawn = CapsuleMotor.Local;
                if (pawn && Time.realtimeSinceStartup >= _nextReport)
                {
                    _nextReport = Time.realtimeSinceStartup + 5f;
                    var p = pawn.transform.position;
                    Debug.Log($"LAB BOT position x={p.x:0.00} y={p.y:0.00} z={p.z:0.00}");
                }
                return;
            }
            if (_joined) Application.Quit(0);
        }
    }
}
#endif
