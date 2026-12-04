#if UNITY_EDITOR || CAPSULE_SMOKE_TESTS
using Unity.Entities;
using UnityEngine;

namespace CapsuleGame
{
    // This system is updated explicitly by the server's PurrDiction tick. It never runs
    // in Unity's default world or on a frame clock, so replay cannot advance it implicitly.
    public struct LabBotSteering : IComponentData
    {
        public uint ActorId;
        public Vector2 Move;
    }

    [DisableAutoCreation]
    public partial class LabBotSteeringSystem : SystemBase
    {
        public ulong Tick;

        protected override void OnUpdate()
        {
            foreach (var motion in SystemAPI.Query<RefRW<LabBotSteering>>())
            {
                int leg = (int)((Tick / 120 + motion.ValueRO.ActorId) % 4);
                motion.ValueRW.Move = leg switch
                {
                    0 => Vector2.right,
                    1 => Vector2.up,
                    2 => Vector2.left,
                    _ => Vector2.down
                };
            }
        }
    }
}
#endif
