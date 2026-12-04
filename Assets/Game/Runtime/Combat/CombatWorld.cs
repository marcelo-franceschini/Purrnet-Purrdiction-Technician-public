using System;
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
        readonly CombatActor[] _actors = new CombatActor[CombatContract.MaxActors];
        readonly CombatHit[] _hits = new CombatHit[CombatContract.HitBudget];
        readonly CombatHitSet _hitSet = new CombatHitSet();
        readonly VictimSet[] _victimsBefore = new VictimSet[CombatContract.MaxActors];
        readonly CombatProjectile[] _spawned = new CombatProjectile[CombatContract.MaxBoltsPerActor];
        int _actorCount, _hitCount;
        bool _hitOverflow;
        public int ActorCount => _actorCount;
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
            for (int i = 0; i < _actorCount; i++)
            if (_actors[i] && _actors[i].ObjectId == id)
                return _actors[i];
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
        void GatherActors()
        {
            _actorCount = 0;
            for (int i = 0; i < CombatActor.Actors.Count; i++)
            {
                var a = CombatActor.Actors[i];
                if (!a || !a.Participates(Network))
                    continue;
                if (_actorCount >= _actors.Length)
                    throw new InvalidOperationException("Combat actor limit exceeded.");
                int at = _actorCount++;
                while (at > 0 && _actors[at - 1].ObjectId > a.ObjectId)
                {
                    _actors[at] = _actors[at - 1];
                    at--;
                }
                _actors[at] = a;
            }
        }
        static readonly ProfilerMarker StepMarker = new ProfilerMarker("CombatWorld.Step");

        public void Step(float delta)
        {
            using var stepScope = StepMarker.Auto();
            var network = Network;
            ulong tick = network.LocalTickInContext;
            if (!currentState.BeginTick(tick))
                return;
            _hitSet.Begin();
            GatherActors();
            _hitCount = 0;
            _hitOverflow = false;
            CombatQueries.BeginPass();
            for (int i = 0; i < _actorCount; i++)
                _victimsBefore[i] = _actors[i].State.victims;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            CombatTraceHub.BeginPass();
#endif
            Physics.SyncTransforms();
            for (int i = 0; i < _actorCount; i++)
            {
                var a = _actors[i];
                if (!a.Stepped(network) || !a.State.Alive)
                    continue;
                ref var s = ref a.State;
                if (s.phase == CastPhase.Active && s.ability == AbilityId.Strike)
                {
                    MeleeAttack(a,tick);
                }
                if (!s.pending)
                    continue;
                if ((s.ability == AbilityId.Ray || s.ability == AbilityId.Channel) &&
                    AbilityDefinitions.Get(s.ability,s.definition).Delivery == AbilityDelivery.Line)
                {
                    s.pending = false;
                    RayAttack(a);
                }
            }
            CombatShotWorld.GatherBolts(network);
            CombatShotWorld.StepBolts(this, delta);
            CombatShotWorld.GatherAreas(network);
            CombatShotWorld.StepAreas(this, tick);
            if (!_hitOverflow)
            {
                int retained = 0;
                for (int i = 0; i < _hitCount; i++)
                {
                    var inserted = _hitSet.Add(_hits[i]);
                    if (inserted == CombatHitSet.Result.Duplicate)
                    {
                        currentState.duplicateHits++;
                        continue;
                    }
                    if (inserted == CombatHitSet.Result.Full)
                    {
                        _hitOverflow = true;
                        break;
                    }
                    _hits[retained++] = _hits[i];
                }
                _hitCount = retained;
            }
            if (!_hitOverflow)
            {
                for (int i = 0; i < _hitCount; i++)
                {
                    var h = _hits[i];
                    if (!h.target || !h.target.Key.Same(h.targetKey))
                        continue;
                    int applied = CombatEffects.Apply(ref h.target.State, h.damage, h.slow, h.stun, h.knock, tick);
                    ModifierEffects.Apply(ref h.target.State, h.modifier, h.sourceKey, tick);
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
                    CombatTraceHub.Effect(this,h,applied);
#endif
                    if (applied > 0)
                    {
                        currentState.hits++;
                        if (h.source)
                        {
                            h.source.State.hits++;
                            h.source.State.damageDealt += (uint)applied;
                        }
                    }
                }
            }
            else
            {
                currentState.overflows++;
                for (int i = 0; i < _actorCount; i++)
                    _actors[i].State.victims = _victimsBefore[i];
                CombatShotWorld.AbortGathered(this);
            }
            if (CombatQueries.Overflows > 0)
                currentState.overflows += (uint)CombatQueries.Overflows;
            for (int i = 0; i < _actorCount; i++)
            {
                var target = _actors[i];
                if (!target.Stepped(network))
                    continue;
                int applied = ModifierEffects.TickDot(ref target.State, tick, out var sourceKey);
                if (applied <= 0)
                    continue;
                currentState.hits++;
                var source = FindActor(sourceKey.id);
                if (source && source.State.life == sourceKey.life)
                {
                    source.State.hits++;
                    source.State.damageDealt += (uint)applied;
                }
            }
            LastQueryWork = CombatQueries.Work;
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
    }
}
