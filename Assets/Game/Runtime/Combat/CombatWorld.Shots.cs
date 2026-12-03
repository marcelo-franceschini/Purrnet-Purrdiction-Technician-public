using System;
using PurrNet;
using PurrNet.Prediction;
using Unity.Profiling;
using UnityEngine;

namespace CapsuleGame.Combat
{
    public sealed partial class CombatWorld
    {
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
    }
}
