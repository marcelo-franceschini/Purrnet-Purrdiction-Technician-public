using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // An actor's working copy of its CombatState. It exists only while CombatWorld's step has loaded the actor: Load copies the
    // predicted state in and Store copies it back out. Outside that span the predicted state is the truth, because PurrNet
    // snapshots and rolls it back.
    public struct ActorCombatState : IComponentData
    {
        public CombatState value;
    }

    // Where the actor stands at the start of the step. Phases read this, not the transform: an actor does not move during a step.
    public struct ActorPose : IComponentData
    {
        public Vector3 position;
    }

    // The ECS side of every actor, in CombatEcs's world. An actor owns one entity, created by its first Load and destroyed
    // from OnDisable. The GameObject keeps its transform and its PurrNet identity.
    public static class CombatActorWorld
    {
        static readonly Dictionary<CombatActor, Entity> ActorEntity = new Dictionary<CombatActor, Entity>();
        static int _seen;

        static EntityManager Entities
        {
            get
            {
                var manager = CombatEcs.Manager;
                if (CombatEcs.Replaced(ref _seen)) Forget();
                return manager;
            }
        }

        static Entity Ensure(CombatActor actor)
        {
            var manager = Entities;
            if (ActorEntity.TryGetValue(actor, out var entity) && manager.Exists(entity)) return entity;
            entity = manager.CreateEntity(typeof(ActorCombatState), typeof(ActorPose));
            ActorEntity[actor] = entity;
            return entity;
        }

        // Copy-in at the start of a step. PurrNet may have rewritten the predicted state since the last step, so it is taken again.
        public static void Load(CombatActor actor)
        {
            var entity = Ensure(actor);
            var manager = Entities;
            manager.SetComponentData(entity, new ActorCombatState { value = actor.Predicted });
            manager.SetComponentData(entity, new ActorPose { position = actor.transform.position });
            actor.SetWorking(true);
        }

        // The working copy, valid while the actor is loaded. Only a step that loaded the actor reads or writes it.
        public static ref CombatState Working(CombatActor actor) =>
            ref Entities.GetComponentDataRW<ActorCombatState>(ActorEntity[actor]).ValueRW.value;

        // The position copied in at Load. Only valid while the actor is loaded.
        public static Vector3 Position(CombatActor actor) => Entities.GetComponentData<ActorPose>(ActorEntity[actor]).position;

        // Copy-out at the end of a step. An actor disabled mid-step has already handed its copy back in Unbind.
        public static void Store(CombatActor actor)
        {
            if (!actor.Working) return;
            if (CombatEcs.Alive && ActorEntity.TryGetValue(actor, out var entity) && Entities.Exists(entity))
                actor.Predicted = Entities.GetComponentData<ActorCombatState>(entity).value;
            actor.SetWorking(false);
        }

        // From OnDisable. A disabled actor that is mid-step hands its working copy back to the predicted state first.
        public static void Unbind(CombatActor actor)
        {
            if (ActorEntity.TryGetValue(actor, out var entity))
            {
                ActorEntity.Remove(actor);
                if (CombatEcs.Alive && Entities.Exists(entity))
                {
                    if (actor.Working) actor.Predicted = Entities.GetComponentData<ActorCombatState>(entity).value;
                    Entities.DestroyEntity(entity);
                }
            }
            actor.SetWorking(false);
        }

        // Called by CombatEcs when the world is dropped: the next Load recreates each entity.
        public static void Forget() => ActorEntity.Clear();
    }
}
