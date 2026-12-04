using System;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // The phases of a combat step as static code over the step entity's buffers and the actors' components. CombatSystems runs
    // them in order; CombatWorld keeps the entry points that the rules and the checks call. Each body is the one CombatWorld had.
    public static class CombatPhases
    {
        // The projectiles of one SpawnBolt call. A later failure of the same call deletes them again.
        static readonly CombatProjectile[] Spawned = new CombatProjectile[CombatContract.MaxBoltsPerActor];

        // Clears the hits, takes the overflow flag down and snapshots every actor's victims for an overflow restore.
        public static void Begin(CombatWorld owner)
        {
            CombatStepWorld.TruncateHits(0);
            CombatStepWorld.HitOverflow = false;
            CombatQueries.BeginPass();
            var victims = CombatStepWorld.Victims;
            victims.Clear();
            for (int i = 0; i < CombatStepWorld.ActorCount; i++)
                victims.Add(new ActorVictims { before = CombatStepWorld.ActorAt(i).State.victims });
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            CombatTraceHub.BeginPass();
#endif
            Physics.SyncTransforms();
        }

        // The melee and ray phases of every gathered actor, in objectId order.
        public static void Actors(CombatWorld owner, ulong tick)
        {
            var network = owner.Network;
            for (int i = 0; i < CombatStepWorld.ActorCount; i++)
            {
                var a = CombatStepWorld.ActorAt(i);
                if (!a.Stepped(network) || !a.State.Alive)
                    continue;
                ref var s = ref a.State;
                if (s.phase == CastPhase.Active && s.ability == AbilityId.Strike)
                    Melee(owner, a, tick);
                if (!s.pending)
                    continue;
                if ((s.ability == AbilityId.Ray || s.ability == AbilityId.Channel) &&
                    AbilityDefinitions.Get(s.ability, s.definition).Delivery == AbilityDelivery.Line)
                {
                    s.pending = false;
                    Ray(owner, a);
                }
            }
        }

        // Bolts, then areas, each in objectId order.
        public static void Shots(CombatWorld owner, ulong tick, float delta)
        {
            var network = owner.Network;
            CombatShotWorld.GatherBolts(network);
            CombatShotWorld.StepBolts(owner, delta);
            CombatShotWorld.GatherAreas(network);
            CombatShotWorld.StepAreas(owner, tick);
        }

        // Deduplicates the hits and applies them. When the hits overflowed, the step's effects are dropped and every bolt and area aborts.
        public static void Hits(CombatWorld owner, ulong tick)
        {
            if (!CombatStepWorld.HitOverflow)
                Deduplicate(owner);
            if (!CombatStepWorld.HitOverflow)
            {
                var hits = CombatStepWorld.Hits;
                for (int i = 0; i < hits.Length; i++)
                {
                    var h = hits[i];
                    var source = CombatStepWorld.HitSource(i);
                    var target = CombatStepWorld.HitTarget(i);
                    if (!target || !target.Key.Same(h.targetKey))
                        continue;
                    int applied = CombatEffects.Apply(ref target.State, h.damage, h.slow, h.stun, h.knock, tick);
                    ModifierEffects.Apply(ref target.State, h.modifier, h.sourceKey, tick);
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
                    CombatTraceHub.Effect(owner, h, applied, target);
#endif
                    if (applied > 0)
                    {
                        owner.RecordHit();
                        if (source)
                        {
                            source.State.hits++;
                            source.State.damageDealt += (uint)applied;
                        }
                    }
                }
            }
            else
            {
                owner.RecordOverflow(1);
                var victims = CombatStepWorld.Victims;
                for (int i = 0; i < CombatStepWorld.ActorCount; i++)
                    CombatStepWorld.ActorAt(i).State.victims = victims[i].before;
                CombatShotWorld.AbortGathered(owner);
            }
            if (CombatQueries.Overflows > 0)
                owner.RecordOverflow((uint)CombatQueries.Overflows);
        }

        // Damage over time of every gathered actor, then the query work of the pass.
        public static void DamageOverTime(CombatWorld owner, ulong tick)
        {
            var network = owner.Network;
            for (int i = 0; i < CombatStepWorld.ActorCount; i++)
            {
                var target = CombatStepWorld.ActorAt(i);
                if (!target.Stepped(network))
                    continue;
                int applied = ModifierEffects.TickDot(ref target.State, tick, out var sourceKey);
                if (applied <= 0)
                    continue;
                owner.RecordHit();
                var source = owner.FindActor(sourceKey.id);
                if (source && source.State.life == sourceKey.life)
                {
                    source.State.hits++;
                    source.State.damageDealt += (uint)applied;
                }
            }
            owner.RecordQueryWork(CombatQueries.Work);
        }

        // A hit whose key was already seen in this step is dropped; the others are kept in order, moved forward over the dropped ones.
        static void Deduplicate(CombatWorld owner)
        {
            var hits = CombatStepWorld.Hits;
            int retained = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                var inserted = CombatStepWorld.HitSet.Add(hits[i]);
                if (inserted == CombatHitSet.Result.Duplicate)
                {
                    owner.RecordDuplicateHit();
                    continue;
                }
                if (inserted == CombatHitSet.Result.Full)
                {
                    CombatStepWorld.HitOverflow = true;
                    break;
                }
                if (retained != i)
                    CombatStepWorld.KeepHit(i, retained);
                retained++;
            }
            hits.ResizeUninitialized(retained);
        }

        public static void Melee(CombatWorld owner, CombatActor actor, ulong tick)
        {
            ref var s = ref actor.State;
            var d = AbilityDefinitions.Get(s.ability, s.definition);
            Vector3 origin = actor.Position + Vector3.up;
            if (d.arc)
            {
                float progress = Mathf.Clamp01((tick - (s.phaseUntil - (ulong)d.spec.active)) / (float)d.spec.active);
                float next = Mathf.Min(1, progress + 1f / d.spec.active);
                Vector3 previousOrigin = s.hasAnchor ? s.lastAnchor : origin;
                float travel = Vector3.Distance(previousOrigin, origin) + (next - progress) *
                    (d.thrust ? Mathf.PI * d.spec.range : d.sweepDegrees * Mathf.Deg2Rad * d.spec.range);
                int subdivisions = Mathf.Max(1, Mathf.CeilToInt(travel / d.spec.radius));
                if (subdivisions > 16)
                {
                    AbilitySimulation.Reject(ref s, CombatFailure.QueryLimit);
                    AbilitySimulation.Cancel(ref s, tick);
                    return;
                }
                for (int i = 0; i <= subdivisions; i++)
                {
                    float t = i / (float)subdivisions;
                    var from = Vector3.Lerp(previousOrigin, origin, t);
                    var weaponShape = AbilityDefinitions.WeaponShape(d, from, s.direction, Mathf.Lerp(progress, next, t));
                    OverlapAttack(owner, actor, actor.Key, s.activations, s.ability, weaponShape, s.pendingDamage, 0, true, s.castModifier,
                        definition: s.definition);
                }
                s.lastAnchor = origin;
                s.hasAnchor = true;
                return;
            }
            Vector3 center = origin + s.direction * d.forwardOffset;
            var shape = d.radial ? CombatShape.Cylinder(center, d.spec.radius, d.areaHeight) :
                CombatShape.Box(s.hasAnchor ? s.lastAnchor : center, d.spec.halfExtents, Quaternion.LookRotation(s.direction, Vector3.up));
            if (!d.radial)
            {
                shape.end = center;
                shape.swept = s.hasAnchor;
            }
            OverlapAttack(owner, actor, actor.Key, s.activations, s.ability, shape, s.pendingDamage, 0, true, s.castModifier, definition: s.definition);
            s.lastAnchor = center;
            s.hasAnchor = true;
        }

        // The beam of a Ray or Channel cast as one segment query. Public so the checks can run it outside a step.
        public static void Ray(CombatWorld owner, CombatActor source)
        {
            ref var s = ref source.State;
            var definition = AbilityDefinitions.Get(s.ability, s.definition);
            var spec = definition.spec;
            if (!definition.announced && definition.turnDegrees <= 0) s.direction = AbilitySimulation.Direction(source.Position, s.aim);
            var origin = definition.announced ? s.castOrigin : source.Position + Vector3.up;
            var shape = CombatShape.Ray(origin, origin + s.direction * spec.range, s.ability == AbilityId.Channel ? spec.radius : 0);
            double history = s.ability == AbilityId.Ray && !definition.announced ? s.lagTick : -1;
            VictimSet victims = default;
            SegmentAttack(owner, source, source.Key, s.activations, definition, shape, s.pendingDamage, s.castModifier, ref victims,
                out _, out var failure, s.ability == AbilityId.Channel ? s.pulses : 0, history: history);
            if (failure != CombatFailure.None)
            {
                AbilitySimulation.Reject(ref s, failure);
                return;
            }
        }

        public static void OverlapAttack(CombatWorld owner, CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatShape shape,
            int damage, int slow, bool deduplicate, ModifierId modifier = ModifierId.None, uint pulse = 0,
            AbilityDefinitionId definition = AbilityDefinitionId.None)
        {
            var ledger = source.State.victims;
            OverlapAttackLedger(owner, source, sourceKey, activation, ability, shape, damage, slow, deduplicate, ref ledger, modifier, pulse, definition);
            if (deduplicate) source.State.victims = ledger;
        }

        public static bool OverlapAttackLedger(CombatWorld owner, CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatShape shape,
            int damage, int slow, bool deduplicate, ref VictimSet victims, ModifierId modifier = ModifierId.None, uint pulse = 0,
            AbilityDefinitionId definition = AbilityDefinitionId.None)
        {
            int startHit = CombatStepWorld.Hits.Length;
            var oldVictims = victims;
            int count = CombatQueries.Query(shape, source, owner.Network, -1, out var failure);
            if (failure != CombatFailure.None)
            {
                owner.Trace(source, activation, ability, shape, default, failure, sourceKey: sourceKey, definition: definition, pulse: pulse);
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
                    CombatStepWorld.TruncateHits(startHit);
                    victims = oldVictims;
                    owner.Trace(source, activation, ability, shape, hit, CombatFailure.QueryLimit, sourceKey: sourceKey, definition: definition, pulse: pulse);
                    return false;
                }
                Vector3 visibilityOrigin = ability == AbilityId.Strike ? source.Position + Vector3.up : shape.end;
                if (!CombatQueries.Visible(visibilityOrigin, victim, out failure))
                {
                    owner.Trace(source, activation, ability, shape, hit, failure == CombatFailure.None ? CombatFailure.Placement : failure,
                        sourceKey: sourceKey, definition: definition, pulse: pulse);
                    if (failure == CombatFailure.QueryLimit)
                    {
                        CombatStepWorld.TruncateHits(startHit);
                        victims = oldVictims;
                        return false;
                    }
                    continue;
                }
                if (deduplicate && !victims.Add(victim.Key))
                {
                    CombatStepWorld.TruncateHits(startHit);
                    victims = oldVictims;
                    owner.Trace(source, activation, ability, shape, hit, CombatFailure.QueryLimit, sourceKey: sourceKey, definition: definition, pulse: pulse);
                    return false;
                }
                victimCount++;
                AddHit(source, sourceKey, activation, ability, victim, damage, slow, 0, Vector3.zero, modifier, pulse, definition);
                owner.Trace(source, activation, ability, shape, hit, CombatFailure.None, sourceKey: sourceKey, definition: definition, pulse: pulse);
            }
            if (victimCount == 0)
                owner.Trace(source, activation, ability, shape, default, CombatFailure.None, sourceKey: sourceKey, definition: definition, pulse: pulse);
            return !CombatStepWorld.HitOverflow;
        }

        // One query along a segment: actor contacts may continue, the first world contact always blocks. The caller owns the value
        // ledger and restores it with the projectile or cast snapshot.
        public static int SegmentAttack(CombatWorld owner, CombatActor source, ActorKey sourceKey, uint activation, AbilityDefinition definition,
            CombatShape shape, int damage, ModifierId modifier, ref VictimSet victims, out CombatContact blocker, out CombatFailure failure,
            uint pulse = 0, byte emission = 0, byte pass = 0, double history = -1, Vector3 knock = default)
        {
            blocker = default;
            int start = CombatStepWorld.Hits.Length, accepted = 0;
            var before = victims;
            int count = CombatQueries.Query(shape, source, owner.Network, history, out failure);
            if (failure != CombatFailure.None)
            {
                owner.Trace(source, activation, definition.spec.id, shape, default, failure, history, sourceKey, definition.key, pulse, emission, pass);
                return 0;
            }
            for (int i = 0; i < count; i++)
            {
                var hit = CombatQueries.Contact(i);
                if (hit.world)
                {
                    blocker = hit;
                    owner.Trace(source, activation, definition.spec.id, shape, hit, CombatFailure.None, history, sourceKey, definition.key, pulse,
                        emission, pass);
                    break;
                }
                if (!hit.actor || victims.Contains(hit.actor.Key)) continue;
                if (!victims.Add(hit.actor.Key))
                {
                    CombatStepWorld.TruncateHits(start);
                    victims = before;
                    failure = CombatFailure.QueryLimit;
                    owner.Trace(source, activation, definition.spec.id, shape, hit, failure, history, sourceKey, definition.key, pulse, emission, pass);
                    return 0;
                }
                AddHit(source, sourceKey, activation, definition.spec.id, hit.actor, damage, 0, 0, knock, modifier, pulse, definition.key, emission, pass);
                if (CombatStepWorld.HitOverflow)
                {
                    CombatStepWorld.TruncateHits(start);
                    victims = before;
                    failure = CombatFailure.QueryLimit;
                    return 0;
                }
                accepted++;
                owner.Trace(source, activation, definition.spec.id, shape, hit, CombatFailure.None, history, sourceKey, definition.key, pulse, emission, pass);
                if (definition.contacts == ContactPolicy.First)
                {
                    blocker = hit;
                    break;
                }
            }
            if (count == 0)
                owner.Trace(source, activation, definition.spec.id, shape, default, CombatFailure.None, history, sourceKey, definition.key, pulse,
                    emission, pass);
            return accepted;
        }

        // The nearest visible eligible actor inside the homing cone, in gathered order.
        public static ActorKey HomingTarget(CombatActor source, Vector3 origin, Vector3 direction, out CombatFailure failure)
        {
            failure = CombatFailure.None;
            ActorKey selected = default;
            float bestAngle = float.MaxValue, bestDistance = float.MaxValue;
            for (int i = 0; i < CombatStepWorld.ActorCount; i++)
            {
                var actor = CombatStepWorld.ActorAt(i);
                if (!actor || actor == source || !actor.State.Alive || !CombatContract.CanTarget(source, actor)) continue;
                Vector3 delta = actor.Position + Vector3.up - origin;
                float distance = delta.magnitude, angle = Vector3.Angle(direction, delta);
                if (distance > 12 || angle > 15 || angle > bestAngle + .0001f ||
                    Mathf.Abs(angle - bestAngle) <= .0001f && distance >= bestDistance) continue;
                if (!CombatQueries.Visible(origin, actor, out failure))
                {
                    if (failure != CombatFailure.None) return default;
                    continue;
                }
                bestAngle = angle;
                bestDistance = distance;
                selected = actor.Key;
            }
            return selected;
        }

        public static bool AreaTrigger(CombatWorld owner, CombatActor source, Vector3 center, out CombatFailure failure)
        {
            int count = CombatQueries.Query(CombatShape.Cylinder(center, 1, 2), source, owner.Network, -1, out failure);
            if (failure != CombatFailure.None) return false;
            for (int i = 0; i < count; i++)
            {
                var actor = CombatQueries.Contact(i).actor;
                if (!actor) continue;
                if (CombatQueries.Visible(center, actor, out failure)) return true;
                if (failure != CombatFailure.None) return false;
            }
            return false;
        }

        public static void AddHit(CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatActor target, int damage, int slow,
            int stun, Vector3 knock, ModifierId modifier = ModifierId.None, uint pulse = 0, AbilityDefinitionId definition = AbilityDefinitionId.None,
            byte emission = 0, byte pass = 0)
        {
            if (!CombatContract.CanTarget(source, target))
                return;
            if (CombatStepWorld.Hits.Length >= CombatContract.HitBudget)
            {
                CombatStepWorld.HitOverflow = true;
                return;
            }
            CombatStepWorld.AppendHit(source, target, new CombatHit
            {
                sourceKey = sourceKey, activation = activation, ability = ability, definition = definition, targetKey = target.Key, damage = damage,
                slow = slow, stun = stun, knock = knock, modifier = modifier, pulse = pulse, emission = emission, pass = pass,
            });
        }

        public static void SpawnPending(CombatWorld owner, CombatActor actor)
        {
            if (!actor || !actor.Stepped(owner.Network) || !actor.State.Alive || !actor.State.pending)
                return;
            var ability = actor.State.ability;
            var definition = AbilityDefinitions.Get(ability, actor.State.definition);
            if (definition.Delivery != AbilityDelivery.Projectile && definition.Delivery != AbilityDelivery.Area)
                return;
            actor.State.pending = false;
            if (definition.Delivery == AbilityDelivery.Area)
            {
                if (!AbilitySimulation.ValidPlacement(actor.Position, actor.State.aim, AbilityDefinitions.Get(ability, actor.State.definition).spec.range))
                {
                    AbilitySimulation.Reject(ref actor.State, CombatFailure.Placement);
                    return;
                }
                SpawnArea(owner, actor, owner.Network.LocalTickInContext);
            }
            else
                SpawnBolt(owner, actor);
        }

        static void SpawnBolt(CombatWorld owner, CombatActor a)
        {
            ref var s = ref a.State;
            if (!owner.Capacity(a.ObjectId, s.ability, s.definition))
            {
                AbilitySimulation.Reject(ref s, CombatFailure.Capacity);
                return;
            }
            s.direction = AbilitySimulation.Direction(a.Position, s.aim);
            var definition = AbilityDefinitions.Get(s.ability, s.definition);
            int count = 0;
            try
            {
                for (byte i = 0; i < definition.EmissionCount; i++)
                {
                    var direction = CombatProjectile.EmissionDirection(s.direction, definition, i);
                    var position = a.Position + Vector3.up;
                    var rotation = Quaternion.LookRotation(direction, Vector3.up);
                    var shot = owner.Network.Spawn<CombatProjectile>(owner.projectilePrefab, position, rotation, a.Identity.owner);
                    if (shot == null)
                        throw new InvalidOperationException("Registered combat projectile creation failed.");
                    Spawned[count++] = shot;
                    shot.Initialize(CombatProjectile.Data.Create(a.Key, s.activations, s.ability, s.definition, s.castModifier,
                        direction, s.pendingDamage, i, position, s.aim, s.ability == AbilityId.Channel ? s.pulses : 0));
                }
            }
            catch
            {
                for (int i = 0; i < count; i++)
                    if (Spawned[i]) owner.Delete(Spawned[i]);
                throw;
            }
            finally
            {
                Array.Clear(Spawned, 0, count);
            }
        }

        static void SpawnArea(CombatWorld owner, CombatActor a, ulong tick)
        {
            ref var s = ref a.State;
            if (!owner.Capacity(a.ObjectId, s.ability, s.definition))
            {
                AbilitySimulation.Reject(ref s, CombatFailure.Capacity);
                return;
            }
            var area = owner.Network.Spawn<CombatArea>(owner.areaPrefab, s.aim, Quaternion.identity, a.Identity.owner);
            if (area == null)
                throw new InvalidOperationException("Registered combat area creation failed.");
            area.Initialize(CombatArea.Data.Create(a.Key, s.activations, s.castModifier, s.definition, tick));
        }
    }
}
