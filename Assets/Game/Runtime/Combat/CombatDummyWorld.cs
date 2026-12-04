using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // One simulation step of a combat dummy, written by CombatDummy right before PurrNet's tick runs.
    public struct DummyStepInput : IComponentData
    {
        public ulong tick;
        public float dt;
    }

    // Enabled only while its dummy has a step waiting for CombatDummyStepSystem.
    public struct DummyStepPending : IComponentData, IEnableableComponent
    {
    }

    // The ECS home of every combat dummy's simulation state, in CombatEcs's world. Each CombatDummy owns one entity whose Data
    // component (movement plus combat state) is the simulated state. PurrNet still calls the identities one at a time and
    // still owns prediction, rollback and transport: each call copies the predicted state in, runs the pending step through the
    // system, and copies the result back out. Physics stays on the CharacterController, which is GameObject state and is
    // documented as an exception.
    public static class CombatDummyWorld
    {
        static CombatDummyStepSystem _system;

        // Called by CombatEcs when it creates the world.
        public static void CreateSystems(World world)
        {
            _system = world.GetOrCreateSystemManaged<CombatDummyStepSystem>();
        }

        public static bool Exists(Entity dummy) =>
            CombatEcs.Alive && dummy != Entity.Null && CombatEcs.Manager.Exists(dummy);

        public static Entity Create(CombatDummy body)
        {
            var manager = CombatEcs.Manager;
            var dummy = manager.CreateEntity(typeof(CombatDummy.Data), typeof(DummyStepInput), typeof(DummyStepPending));
            manager.SetComponentEnabled<DummyStepPending>(dummy, false);
            _system.Bodies[dummy] = body;
            return dummy;
        }

        public static void Step(Entity dummy, ref CombatDummy.Data state, float dt, ulong tick)
        {
            var manager = CombatEcs.Manager;
            manager.SetComponentData(dummy, state);
            manager.SetComponentData(dummy, new DummyStepInput { tick = tick, dt = dt });
            manager.SetComponentEnabled<DummyStepPending>(dummy, true);
            _system.Update();
            state = manager.GetComponentData<CombatDummy.Data>(dummy);
        }

        public static void Destroy(ref Entity dummy)
        {
            if (Exists(dummy))
            {
                _system.Bodies.Remove(dummy);
                CombatEcs.Manager.DestroyEntity(dummy);
            }
            dummy = Entity.Null;
        }
    }

    [DisableAutoCreation]
    public partial class CombatDummyStepSystem : SystemBase
    {
        public readonly Dictionary<Entity, CombatDummy> Bodies = new Dictionary<Entity, CombatDummy>();

        protected override void OnUpdate()
        {
            foreach (var (state, step, entity) in SystemAPI.Query<RefRW<CombatDummy.Data>, RefRO<DummyStepInput>>()
                         .WithAll<DummyStepPending>().WithEntityAccess())
            {
                var request = step.ValueRO;
                var current = state.ValueRO;
                Bodies[entity].StepSimulation(ref current, request.dt, request.tick);
                state.ValueRW = current;
                EntityManager.SetComponentEnabled<DummyStepPending>(entity, false);
            }
        }
    }
}
