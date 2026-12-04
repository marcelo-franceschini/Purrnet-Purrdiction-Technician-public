using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

namespace CapsuleGame
{
    // One simulation step of a capsule pawn, written by CapsuleMotor right before PurrNet's tick runs.
    public struct PawnStepInput : IComponentData
    {
        public CapsuleMotor.MoveInput input;
        public ulong tick;
        public double lagCompensationTick;
        public uint actorId;
        public float dt;
    }

    // Enabled only while its pawn has a step waiting for CapsulePawnStepSystem.
    public struct PawnStepPending : IComponentData, IEnableableComponent
    {
    }

    // The ECS home of every capsule pawn's simulation state. Each CapsuleMotor owns one entity whose
    // MoveState component (movement plus combat state) is the simulated state. PurrNet still calls the
    // identities one at a time and still owns prediction, rollback and transport: each call copies the
    // predicted state in, runs the pending step through the system, and copies the result back out.
    // Physics stays on the CharacterController, which is GameObject state and is documented as an exception.
    public static class CapsulePawnWorld
    {
        static World _world;

        public static World World
        {
            get
            {
                if (_world == null || !_world.IsCreated)
                {
                    _world = new World("Capsule pawns");
                    _world.GetOrCreateSystemManaged<CapsulePawnStepSystem>();
                }
                return _world;
            }
        }

        static CapsulePawnStepSystem StepSystem => World.GetExistingSystemManaged<CapsulePawnStepSystem>();

        public static bool Exists(Entity pawn)
        {
            return _world != null && _world.IsCreated && pawn != Entity.Null && _world.EntityManager.Exists(pawn);
        }

        public static Entity Create(CapsuleMotor body)
        {
            var manager = World.EntityManager;
            var pawn = manager.CreateEntity(typeof(CapsuleMotor.MoveState), typeof(PawnStepInput), typeof(PawnStepPending));
            manager.SetComponentEnabled<PawnStepPending>(pawn, false);
            StepSystem.Bodies[pawn] = body;
            return pawn;
        }

        public static void Step(Entity pawn, CapsuleMotor.MoveInput input, ref CapsuleMotor.MoveState state, float dt,
            ulong tick, double lagCompensationTick, uint actorId)
        {
            var manager = World.EntityManager;
            manager.SetComponentData(pawn, state);
            manager.SetComponentData(pawn, new PawnStepInput
            {
                input = input, tick = tick, lagCompensationTick = lagCompensationTick, actorId = actorId, dt = dt
            });
            manager.SetComponentEnabled<PawnStepPending>(pawn, true);
            StepSystem.Update();
            state = manager.GetComponentData<CapsuleMotor.MoveState>(pawn);
        }

        public static void Destroy(ref Entity pawn)
        {
            if (Exists(pawn))
            {
                StepSystem.Bodies.Remove(pawn);
                _world.EntityManager.DestroyEntity(pawn);
            }
            pawn = Entity.Null;
        }

        // Domain reloads and scene starts drop every pawn; the next Simulate call recreates its entity.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Reset()
        {
            if (_world != null && _world.IsCreated) _world.Dispose();
            _world = null;
        }
    }

    [DisableAutoCreation]
    public partial class CapsulePawnStepSystem : SystemBase
    {
        public readonly Dictionary<Entity, CapsuleMotor> Bodies = new Dictionary<Entity, CapsuleMotor>();

        protected override void OnUpdate()
        {
            foreach (var (state, step, entity) in SystemAPI.Query<RefRW<CapsuleMotor.MoveState>, RefRO<PawnStepInput>>()
                         .WithAll<PawnStepPending>().WithEntityAccess())
            {
                var request = step.ValueRO;
                var current = state.ValueRO;
                Bodies[entity].StepMovement(request.input, ref current, request.dt, request.tick,
                    request.lagCompensationTick, request.actorId);
                state.ValueRW = current;
                EntityManager.SetComponentEnabled<PawnStepPending>(entity, false);
            }
        }
    }
}
