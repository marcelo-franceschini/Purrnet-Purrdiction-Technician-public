using System;
using Unity.Entities;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // The input of one combat step: the tick and the delta that CombatWorld.Step received.
    public struct CombatStepInput : IComponentData
    {
        public ulong tick;
        public float dt;
    }

    // Set by the hit phase when the step's hits overflow the budget: the step then aborts its bolts and areas.
    public struct CombatStepState : IComponentData
    {
        public bool hitOverflow;
    }

    // The victims an actor had before the step. An overflowing step restores them, so its ledger changes are undone.
    public struct ActorVictims : IBufferElementData
    {
        public VictimSet before;
    }

    // The step entity of CombatEcs's world. It holds the step's input and state, the hits in the buffer of CombatHit, and the
    // victim snapshots. The phases are systems that run in a fixed order over this entity and the actors' components.
    public static class CombatStepWorld
    {
        static readonly CombatActor[] Actors = new CombatActor[CombatContract.MaxActors];
        // Managed handles of the hits, index for index with the buffer. A disabled actor stays a target until its step ends,
        // and the actor registry no longer lists it, so the handles cannot be looked up by key.
        static readonly CombatActor[] HitSources = new CombatActor[CombatContract.HitBudget];
        static readonly CombatActor[] HitTargets = new CombatActor[CombatContract.HitBudget];
        static CombatPhaseSystem[] _phases = Array.Empty<CombatPhaseSystem>();
        static Entity _step = Entity.Null;
        static int _seen;

        // Per-step scratch that the hit phase reuses for deduplication. It has no Unity references.
        public static readonly CombatHitSet HitSet = new CombatHitSet();

        public static int ActorCount { get; private set; }

        // Called by CombatEcs when it creates the world: the phases run in this order.
        public static void CreateSystems(World world)
        {
            _phases = new CombatPhaseSystem[]
            {
                world.GetOrCreateSystemManaged<CombatBeginSystem>(),
                world.GetOrCreateSystemManaged<CombatActorSystem>(),
                world.GetOrCreateSystemManaged<CombatShotSystem>(),
                world.GetOrCreateSystemManaged<CombatHitSystem>(),
                world.GetOrCreateSystemManaged<CombatDamageOverTimeSystem>(),
            };
        }

        public static void ClearActors() => ActorCount = 0;

        // Adds an actor to the gathered list, kept in objectId order: that order is the golden's.
        public static void InsertActor(CombatActor actor)
        {
            if (ActorCount >= Actors.Length)
                throw new InvalidOperationException("Combat actor limit exceeded.");
            int at = ActorCount++;
            while (at > 0 && Actors[at - 1].ObjectId > actor.ObjectId)
            {
                Actors[at] = Actors[at - 1];
                at--;
            }
            Actors[at] = actor;
        }

        public static CombatActor ActorAt(int index) => Actors[index];

        public static DynamicBuffer<CombatHit> Hits
        {
            get
            {
                Ensure();
                return CombatEcs.Manager.GetBuffer<CombatHit>(_step);
            }
        }

        public static DynamicBuffer<ActorVictims> Victims
        {
            get
            {
                Ensure();
                return CombatEcs.Manager.GetBuffer<ActorVictims>(_step);
            }
        }

        public static bool HitOverflow
        {
            get
            {
                Ensure();
                return CombatEcs.Manager.GetComponentData<CombatStepState>(_step).hitOverflow;
            }
            set
            {
                Ensure();
                CombatEcs.Manager.SetComponentData(_step, new CombatStepState { hitOverflow = value });
            }
        }

        public static CombatActor HitSource(int index) => HitSources[index];
        public static CombatActor HitTarget(int index) => HitTargets[index];

        public static void AppendHit(CombatActor source, CombatActor target, in CombatHit hit)
        {
            var hits = Hits;
            HitSources[hits.Length] = source;
            HitTargets[hits.Length] = target;
            hits.Add(hit);
        }

        // Moves a retained hit forward in the buffer, with its managed handles, during deduplication.
        public static void KeepHit(int from, int to)
        {
            var hits = Hits;
            hits[to] = hits[from];
            HitSources[to] = HitSources[from];
            HitTargets[to] = HitTargets[from];
        }

        public static void TruncateHits(int count) => Hits.ResizeUninitialized(count);

        // One combat step: the input goes to the step entity, then each phase system runs over it, in CreateSystems's order.
        public static void Run(CombatWorld owner, ulong tick, float delta)
        {
            Ensure();
            CombatEcs.Manager.SetComponentData(_step, new CombatStepInput { tick = tick, dt = delta });
            foreach (var phase in _phases)
            {
                phase.Owner = owner;
                phase.Update();
            }
        }

        // Drops the step entity with the world; the next use recreates it.
        public static void Forget()
        {
            _step = Entity.Null;
            ActorCount = 0;
        }

        static void Ensure()
        {
            var manager = CombatEcs.Manager;
            if (CombatEcs.Replaced(ref _seen)) _step = Entity.Null;
            if (_step != Entity.Null && manager.Exists(_step)) return;
            _step = manager.CreateEntity(typeof(CombatStepInput), typeof(CombatStepState));
            manager.AddBuffer<CombatHit>(_step);
            manager.AddBuffer<ActorVictims>(_step);
        }
    }
}
