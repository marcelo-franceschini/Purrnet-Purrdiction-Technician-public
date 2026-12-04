using PurrNet;
using PurrNet.Prediction;
using Unity.Profiling;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [DefaultExecutionOrder(-1050)]
    public sealed partial class CombatWorld : PredictedIdentity<CombatWorld.Data>
    {
        public struct Data : IPredictedData<Data>
        {
            public uint hits, overflows, duplicateHits;
            public ulong lastStepTick;
            public bool stepped;
            public bool BeginTick(ulong tick)
            {
                if (stepped && tick <= lastStepTick)
                    return false;
                stepped = true;
                lastStepTick = tick;
                return true;
            }
            public void Dispose()
            {
            }
        }
        public AbilityCatalogue catalogue;
        public Shader abilityShader;
        public GameObject projectilePrefab, areaPrefab;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
        public Shader diagnosticShader;
#endif
        public int ActorCount => CombatStepWorld.ActorCount;
        public int LastQueryWork
        {
            get;
            private set;
        }
        public uint HitCount => currentState.hits;
        public uint OverflowCount => currentState.overflows;
        public static CombatWorld Current
        {
            get;
            private set;
        }
        // A catalogue must not change under connected players, so it is replaced only before the network runs.
        public ICombatNetwork Network => CombatNetwork.For(this);
        bool NetworkMatchRunning => Application.isPlaying && Network != null && Network.IsRunning;
        void Awake()
        {
            Current = this;
            if (catalogue)
                CombatContract.Install(catalogue, NetworkMatchRunning);
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if(Application.isPlaying)CombatTraceHub.Attach(this);
#endif
        }
        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Current == this)
                Current = null;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            CombatTraceHub.Detach(this);
#endif
        }
        protected override void Simulate(ref Data state, float delta)
        {
        }
        void Update()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            CombatTraceHub.Flush();
#endif
        }
        protected override void LateSimulate(ref Data state, float delta) => Step(delta);
        public CombatActor FindActor(uint id)
        {
            for (int i = 0; i < CombatStepWorld.ActorCount; i++)
            {
                var actor = CombatStepWorld.ActorAt(i);
                if (actor && actor.ObjectId == id)
                    return actor;
            }
            return null;
        }
        public double RayHistory(uint actorId, ulong capturedTick, ulong currentTick)
        {
            for (int i = 0; i < CombatActor.Actors.Count; i++)
            {
                var actor = CombatActor.Actors[i];
                if (actor && actor.ObjectId == actorId && actor.Network == Network)
                    return AbilitySimulation.ClampHistory(Network.LagCompensationTick(actor.Identity.owner, capturedTick), currentTick);
            }
            return double.NaN;
        }
        public bool Capacity(uint actorId, AbilityId id, AbilityDefinitionId definition = AbilityDefinitionId.None)
        {
            var requested = AbilityDefinitions.Get(id,definition);
            bool projectile = requested.Delivery == AbilityDelivery.Projectile;
            bool area = requested.Delivery == AbilityDelivery.Area;
            if (!projectile && !area) return true;
            int required = projectile ? requested.EmissionCount : 1;
            int reserved = 0;
            for (int i = 0; i < CombatActor.Actors.Count; i++)
            {
                var a = CombatActor.Actors[i];
                if (!a || a.ObjectId == actorId || !a.Participates(Network))
                    continue;
                ref var state = ref a.State;
                if (!CombatContract.Primary(state.ability)) continue;
                var active = AbilityDefinitions.Get(state.ability,state.definition);
                bool waiting = state.pending || state.phase == CastPhase.Windup || state.phase == CastPhase.Charging;
                if (waiting && active.Delivery == requested.Delivery)
                    reserved += projectile ? active.EmissionCount : 1;
            }
            if (projectile)
            {
                int mine = 0, total = 0;
                foreach (var p in CombatShotWorld.LiveBolts)
                {
                    if (!p || !p.isActiveAndEnabled || p.Network != Network)
                        continue;
                    total++;
                    if (p.Snapshot.source.id == actorId)
                        mine++;
                }
                return mine + required <= CombatContract.MaxBoltsPerActor && total + reserved + required <= CombatContract.MaxBolts;
            }
            if (area)
            {
                int mine = 0, total = 0;
                foreach (var p in CombatShotWorld.LiveAreas)
                {
                    if (!p || !p.isActiveAndEnabled || p.Network != Network)
                        continue;
                    total++;
                    if (p.Snapshot.source.id == actorId)
                    {
                        if ((definition == AbilityDefinitionId.Blizzard || definition == AbilityDefinitionId.ProximityTrap || definition == AbilityDefinitionId
                            .SustainedBlizzard) &&
                            p.Snapshot.definition == definition && p.Snapshot.initialized)
                            return false;
                        mine++;
                    }
                }
                return mine + 1 <= CombatContract.MaxAreasPerActor && total + reserved + 1 <= CombatContract.MaxAreas;
            }
            return true;
        }
        // The actors that take part in this step, gathered in objectId order into CombatStepWorld.
        void GatherActors()
        {
            CombatStepWorld.ClearActors();
            for (int i = 0; i < CombatActor.Actors.Count; i++)
            {
                var a = CombatActor.Actors[i];
                if (!a || !a.Participates(Network))
                    continue;
                CombatStepWorld.InsertActor(a);
            }
        }
        static readonly ProfilerMarker StepMarker = new ProfilerMarker("CombatWorld.Step");

        // One step: copy the actors' predicted state into their components, run the phase systems, copy the state back out.
        public void Step(float delta)
        {
            using var stepScope = StepMarker.Auto();
            var network = Network;
            ulong tick = network.LocalTickInContext;
            if (!currentState.BeginTick(tick))
                return;
            CombatStepWorld.HitSet.Begin();
            GatherActors();
            try
            {
                LoadActors();
                CombatStepWorld.Run(this, tick, delta);
            }
            finally
            {
                StoreActors();
            }
        }
        void LoadActors()
        {
            for (int i = 0; i < CombatStepWorld.ActorCount; i++)
                CombatActorWorld.Load(CombatStepWorld.ActorAt(i));
        }

        void StoreActors()
        {
            for (int i = 0; i < CombatStepWorld.ActorCount; i++)
                CombatActorWorld.Store(CombatStepWorld.ActorAt(i));
        }

        public void Delete(PredictedIdentity identity) => Network.Delete(identity);
        public void Trace(CombatActor source, uint activation, AbilityId ability, CombatShape shape, CombatContact hit, CombatFailure failure,
            double history = -1, ActorKey? sourceKey = null, AbilityDefinitionId definition = AbilityDefinitionId.None, uint pulse = 0, byte emission = 0,
            byte pass = 0)
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            CombatTraceHub.Record(this,sourceKey??(source?source.Key:default),activation,ability,shape,hit,failure,history,definition,pulse,emission,pass);
#endif
        }

        // The hits of the step in progress, for the checks that read them after a phase call.
        public int PendingHitCount => CombatStepWorld.Hits.Length;
        public CombatHit PendingHit(int index) => CombatStepWorld.Hits[index];
        public CombatActor PendingHitTarget(int index) => CombatStepWorld.HitTarget(index);
        public void ClearPendingHits() => CombatStepWorld.TruncateHits(0);

        // Counters the phases update. They are PurrNet state, so they change only through this world.
        internal void RecordHit() => currentState.hits++;
        internal void RecordDuplicateHit() => currentState.duplicateHits++;
        internal void RecordOverflow(uint count) => currentState.overflows += count;
        internal void RecordQueryWork(int work) => LastQueryWork = work;
    }
}
