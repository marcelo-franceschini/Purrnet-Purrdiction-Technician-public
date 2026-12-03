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
        readonly CombatProjectile[] _shots = new CombatProjectile[CombatContract.MaxBolts];
        readonly CombatArea[] _areas = new CombatArea[CombatContract.MaxAreas];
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
        bool NetworkMatchRunning => Application.isPlaying && predictionManager && predictionManager.networkManager &&
            (predictionManager.networkManager.isServer || predictionManager.networkManager.isClient);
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
                if (actor && actor.ObjectId == actorId && actor.Manager == predictionManager)
                    return AbilitySimulation.ClampHistory(predictionManager.GetLagCompensationTick(actor.Identity.owner, capturedTick), currentTick);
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
                if (!a || a.ObjectId == actorId || !a.Participates(predictionManager))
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
                for (int i = 0; i < CombatProjectile.Instances.Count; i++)
                {
                    var p = CombatProjectile.Instances[i];
                    if (!p || p.predictionManager != predictionManager)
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
                for (int i = 0; i < CombatArea.Instances.Count; i++)
                {
                    var p = CombatArea.Instances[i];
                    if (!p || p.predictionManager != predictionManager)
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
                if (!a || !a.Participates(predictionManager))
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
            ulong tick = predictionManager.localTickInContext;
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
                if (!a.Stepped(predictionManager) || !a.State.Alive)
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
            int shotCount = 0;
            for (int i = 0; i < CombatProjectile.Instances.Count; i++)
            {
                var p = CombatProjectile.Instances[i];
                if (p && p.Stepped(predictionManager))
                {
                    if (shotCount >= _shots.Length)
                        throw new InvalidOperationException("Bolt world cap exceeded.");
                    _shots[shotCount++] = p;
                }
            }
            SortShots(shotCount);
            for (int i = 0; i < shotCount; i++)
            if (_shots[i] && _shots[i].isActiveAndEnabled)
                _shots[i].Step(this, delta);
            int areaCount = 0;
            for (int i = 0; i < CombatArea.Instances.Count; i++)
            {
                var p = CombatArea.Instances[i];
                if (p && p.Stepped(predictionManager))
                {
                    if (areaCount >= _areas.Length)
                        throw new InvalidOperationException("Area world cap exceeded.");
                    _areas[areaCount++] = p;
                }
            }
            for (int i = 1; i < areaCount; i++)
            {
                var x = _areas[i];
                int j = i - 1;
                while (j >= 0 && (uint)_areas[j].id.objectId > (uint)x.id.objectId)
                {
                    _areas[j + 1] = _areas[j];
                    j--;
                }
                _areas[j + 1] = x;
            }
            for (int i = 0; i < areaCount; i++)
            if (_areas[i] && _areas[i].isActiveAndEnabled)
                _areas[i].Step(this, tick);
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
                for (int i = 0; i < shotCount; i++) if (_shots[i]) _shots[i].Abort(this);
                for (int i = 0; i < areaCount; i++) if (_areas[i]) _areas[i].Abort(this);
            }
            if (CombatQueries.Overflows > 0)
                currentState.overflows += (uint)CombatQueries.Overflows;
            for (int i = 0; i < _actorCount; i++)
            {
                var target = _actors[i];
                if (!target.Stepped(predictionManager))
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
        void SortShots(int count)
        {
            for (int i = 1; i < count; i++)
            {
                var x = _shots[i];
                int j = i - 1;
                while (j >= 0 && (uint)_shots[j].id.objectId > (uint)x.id.objectId)
                {
                    _shots[j + 1] = _shots[j];
                    j--;
                }
                _shots[j + 1] = x;
            }
        }
        public void SpawnPending(CombatActor actor)
        {
            if (!actor || !actor.Stepped(predictionManager) || !actor.State.Alive || !actor.State.pending)
                return;
            var ability = actor.State.ability;
            var definition = AbilityDefinitions.Get(ability,actor.State.definition);
            if (definition.Delivery != AbilityDelivery.Projectile && definition.Delivery != AbilityDelivery.Area)
                return;
            actor.State.pending = false;
            if (definition.Delivery == AbilityDelivery.Area)
            {
                if (!AbilitySimulation.ValidPlacement(actor.transform.position, actor.State.aim, AbilityDefinitions.Get(ability, actor.State.definition).spec
                    .range))
                {
                    AbilitySimulation.Reject(ref actor.State, CombatFailure.Placement);
                    return;
                }
                SpawnArea(actor, predictionManager.localTickInContext);
            }
            else
                SpawnBolt(actor);
        }
        void SpawnBolt(CombatActor a)
        {
            ref var s = ref a.State;
            if (!Capacity(a.ObjectId, s.ability, s.definition))
            {
                AbilitySimulation.Reject(ref s, CombatFailure.Capacity);
                return;
            }
            s.direction = AbilitySimulation.Direction(a.transform.position, s.aim);
            var definition = AbilityDefinitions.Get(s.ability,s.definition);
            int count = 0;
            try
            {
                for (byte i = 0; i < definition.EmissionCount; i++)
                {
                    var direction = CombatProjectile.EmissionDirection(s.direction,definition,i);
                    var position = a.transform.position+Vector3.up;
                    var created = hierarchy.Create(projectilePrefab,position,Quaternion.LookRotation(direction,Vector3.up),a.Identity.owner);
                    if (!created.HasValue || !created.Value.TryGetComponent(predictionManager,out CombatProjectile shot))
                        throw new InvalidOperationException("Registered combat projectile creation failed.");
                    _spawned[count++] = shot;
                    shot.Initialize(CombatProjectile.Data.Create(a.Key,s.activations,s.ability,s.definition,s.castModifier,
                        direction,s.pendingDamage,i,position,s.aim,s.ability==AbilityId.Channel?s.pulses:0));
                }
            }
            catch
            {
                for (int i = 0; i < count; i++) if (_spawned[i]) Delete(_spawned[i]);
                throw;
            }
            finally
            {
                Array.Clear(_spawned,0,count);
            }
        }
        void SpawnArea(CombatActor a, ulong tick)
        {
            ref var s = ref a.State;
            if (!Capacity(a.ObjectId, s.ability, s.definition))
            {
                AbilitySimulation.Reject(ref s, CombatFailure.Capacity);
                return;
            }
            var created = hierarchy.Create(areaPrefab, s.aim, Quaternion.identity, a.Identity.owner);
            if (!created.HasValue || !created.Value.TryGetComponent(predictionManager, out CombatArea area))
                throw new InvalidOperationException("Registered combat area creation failed.");
            area.Initialize(CombatArea.Data.Create(a.Key, s.activations, s.castModifier, s.definition, tick));
        }
        void RayAttack(CombatActor source)
        {
            ref var s = ref source.State;
            var definition = AbilityDefinitions.Get(s.ability, s.definition);
            var spec = definition.spec;
            if (!definition.announced && definition.turnDegrees <= 0) s.direction = AbilitySimulation.Direction(source.transform.position, s.aim);
            var origin = definition.announced ? s.castOrigin : source.transform.position + Vector3.up;
            var shape = CombatShape.Ray(origin,origin+s.direction*spec.range,s.ability==AbilityId.Channel?spec.radius:0);
            double history = s.ability == AbilityId.Ray && !definition.announced ? s.lagTick : -1;
            VictimSet victims = default;
            SegmentAttack(source,source.Key,s.activations,definition,shape,s.pendingDamage,s.castModifier,ref victims,
                out _,out var failure,s.ability==AbilityId.Channel?s.pulses:0,history:history);
            if (failure != CombatFailure.None)
            {
                AbilitySimulation.Reject(ref s, failure);
                return;
            }
        }
        public void OverlapAttack(CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatShape shape, int damage, int slow,
            bool deduplicate, ModifierId modifier = ModifierId.None, uint pulse = 0, AbilityDefinitionId definition = AbilityDefinitionId.None)
        {
            var ledger = source.State.victims;
            OverlapAttackLedger(source,sourceKey,activation,ability,shape,damage,slow,deduplicate,ref ledger,modifier,pulse,definition);
            if (deduplicate) source.State.victims = ledger;
        }
        public bool OverlapAttackLedger(CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatShape shape, int damage, int slow,
            bool deduplicate, ref VictimSet victims, ModifierId modifier = ModifierId.None, uint pulse = 0, AbilityDefinitionId definition = AbilityDefinitionId
            .None)
        {
            int startHit = _hitCount;
            var oldVictims = victims;
            int count = CombatQueries.Query(shape, source, predictionManager, -1, out var failure);
            if (failure != CombatFailure.None)
            {
                Trace(source, activation, ability, shape, default, failure, sourceKey: sourceKey, definition: definition, pulse: pulse);
                return false;
            }
            int victimCount = 0;
            // Copy candidates: nested visibility queries do not overwrite this bounded local work list.
            for (int i = 0; i < count; i++)
            {
                var hit = CombatQueries.Contact(i);
                var victim = hit.actor;
                if (!victim || deduplicate && victims.Contains(victim.Key))
                    continue;
                bool seen = false;
                for (int j = 0; j < i; j++)
                if (CombatQueries.Contact(j).actor == victim)
                {
                    seen = true;
                    break;
                }
                if (seen)
                    continue;
                if (victimCount >= CombatContract.MaxVictims)
                {
                    _hitCount = startHit;
                    victims = oldVictims;
                    Trace(source, activation, ability, shape, hit, CombatFailure.QueryLimit, sourceKey: sourceKey, definition: definition, pulse: pulse);
                    return false;
                }
                Vector3 visibilityOrigin = ability == AbilityId.Strike ? source.transform.position + Vector3.up : shape.end;
                if (!CombatQueries.Visible(visibilityOrigin, victim, out failure))
                {
                    Trace(source, activation, ability, shape, hit, failure == CombatFailure.None ? CombatFailure.Placement : failure, sourceKey: sourceKey,
                        definition: definition, pulse: pulse);
                    if (failure == CombatFailure.QueryLimit)
                    {
                        _hitCount = startHit;
                        victims = oldVictims;
                        return false;
                    }
                    continue;
                }
                if (deduplicate && !victims.Add(victim.Key))
                {
                    _hitCount = startHit;
                    victims = oldVictims;
                    Trace(source,activation,ability,shape,hit,CombatFailure.QueryLimit,sourceKey:sourceKey,definition:definition,pulse:pulse);
                    return false;
                }
                victimCount++;
                AddHit(source, sourceKey, activation, ability, victim, damage, slow, 0, Vector3.zero, modifier, pulse, definition);
                Trace(source, activation, ability, shape, hit, CombatFailure.None, sourceKey: sourceKey, definition: definition, pulse: pulse);
            }
            if (victimCount == 0)
                Trace(source, activation, ability, shape, default, CombatFailure.None, sourceKey: sourceKey, definition: definition, pulse: pulse);
            return !_hitOverflow;
        }
        public void AddHit(CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatActor target, int damage, int slow, int stun,
            Vector3 knock, ModifierId modifier = ModifierId.None, uint pulse = 0, AbilityDefinitionId definition = AbilityDefinitionId.None, byte emission = 0,
            byte pass = 0)
        {
            if (!CombatContract.CanTarget(source, target))
                return;
            var hit = new CombatHit { source = source, sourceKey = sourceKey, activation = activation, ability = ability, definition = definition,
                target = target, targetKey = target.Key, damage = damage, slow = slow, stun = stun, knock = knock, modifier = modifier, pulse = pulse,
                emission = emission, pass = pass };
            if (_hitCount >= _hits.Length)
            {
                _hitOverflow = true;
                return;
            }
            _hits[_hitCount++] = hit;
        }
        public void Delete(PredictedIdentity identity) => hierarchy.Delete(identity);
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
