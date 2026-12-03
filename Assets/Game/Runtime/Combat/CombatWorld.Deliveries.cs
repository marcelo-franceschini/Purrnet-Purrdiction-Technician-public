using UnityEngine;

namespace CapsuleGame.Combat
{
    public sealed partial class CombatWorld
    {
        // One ordered query: actor contacts may continue, the first world contact always blocks.
        // The caller owns the value ledger and restores it with the projectile/cast snapshot.
        public int SegmentAttack(CombatActor source, ActorKey sourceKey, uint activation, AbilityDefinition definition,
            CombatShape shape, int damage, ModifierId modifier, ref VictimSet victims, out CombatContact blocker,
            out CombatFailure failure, uint pulse = 0, byte emission = 0, byte pass = 0, double history = -1, Vector3 knock = default)
        {
            blocker = default;
            int start = _hitCount, accepted = 0;
            var before = victims;
            int count = CombatQueries.Query(shape, source, predictionManager, history, out failure);
            if (failure != CombatFailure.None)
            {
                Trace(source,activation,definition.spec.id,shape,default,failure,history,sourceKey,definition.key,pulse,emission,pass);
                return 0;
            }
            for (int i = 0; i < count; i++)
            {
                var hit = CombatQueries.Contact(i);
                if (hit.world)
                {
                    blocker = hit;
                    Trace(source,activation,definition.spec.id,shape,hit,CombatFailure.None,history,sourceKey,definition.key,pulse,emission,pass);
                    break;
                }
                if (!hit.actor || victims.Contains(hit.actor.Key)) continue;
                if (!victims.Add(hit.actor.Key))
                {
                    _hitCount = start;
                    victims = before;
                    failure = CombatFailure.QueryLimit;
                    Trace(source,activation,definition.spec.id,shape,hit,failure,history,sourceKey,definition.key,pulse,emission,pass);
                    return 0;
                }
                AddHit(source,sourceKey,activation,definition.spec.id,hit.actor,damage,0,0,knock,modifier,pulse,definition.key,emission,pass);
                if (_hitOverflow)
                {
                    _hitCount = start;
                    victims = before;
                    failure = CombatFailure.QueryLimit;
                    return 0;
                }
                accepted++;
                Trace(source,activation,definition.spec.id,shape,hit,CombatFailure.None,history,sourceKey,definition.key,pulse,emission,pass);
                if (definition.contacts == ContactPolicy.First)
                {
                    blocker = hit;
                    break;
                }
            }
            if (count == 0) Trace(source,activation,definition.spec.id,shape,default,CombatFailure.None,history,sourceKey,definition.key,pulse,emission,pass);
            return accepted;
        }

        public ActorKey HomingTarget(CombatActor source, Vector3 origin, Vector3 direction, out CombatFailure failure)
        {
            failure = CombatFailure.None;
            ActorKey selected = default;
            float bestAngle = float.MaxValue, bestDistance = float.MaxValue;
            for (int i = 0; i < _actorCount; i++)
            {
                var actor = _actors[i];
                if (!actor || actor == source || !actor.State.Alive || !CombatContract.CanTarget(source,actor)) continue;
                Vector3 delta = actor.transform.position + Vector3.up - origin;
                float distance = delta.magnitude, angle = Vector3.Angle(direction,delta);
                if (distance > 12 || angle > 15 || angle > bestAngle + .0001f ||
                    Mathf.Abs(angle-bestAngle) <= .0001f && distance >= bestDistance) continue;
                if (!CombatQueries.Visible(origin,actor,out failure))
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

        public bool AreaTrigger(CombatActor source, Vector3 center, out CombatFailure failure)
        {
            int count = CombatQueries.Query(CombatShape.Cylinder(center,1,2),source,predictionManager,-1,out failure);
            if (failure != CombatFailure.None) return false;
            for (int i = 0; i < count; i++)
            {
                var actor = CombatQueries.Contact(i).actor;
                if (!actor) continue;
                if (CombatQueries.Visible(center,actor,out failure)) return true;
                if (failure != CombatFailure.None) return false;
            }
            return false;
        }

        void MeleeAttack(CombatActor actor, ulong tick)
        {
            ref var s = ref actor.State;
            var d = AbilityDefinitions.Get(s.ability,s.definition);
            Vector3 origin = actor.transform.position + Vector3.up;
            if (d.arc)
            {
                float progress = Mathf.Clamp01((tick-(s.phaseUntil-(ulong)d.spec.active))/(float)d.spec.active);
                float next = Mathf.Min(1,progress+1f/d.spec.active);
                Vector3 previousOrigin = s.hasAnchor ? s.lastAnchor : origin;
                float travel = Vector3.Distance(previousOrigin,origin)+(next-progress)*
                    (d.thrust ? Mathf.PI*d.spec.range : d.sweepDegrees*Mathf.Deg2Rad*d.spec.range);
                int subdivisions = Mathf.Max(1,Mathf.CeilToInt(travel/d.spec.radius));
                if (subdivisions > 16)
                {
                    AbilitySimulation.Reject(ref s,CombatFailure.QueryLimit);
                    AbilitySimulation.Cancel(ref s,tick);
                    return;
                }
                for (int i = 0; i <= subdivisions; i++)
                {
                    float t = i/(float)subdivisions;
                    var from = Vector3.Lerp(previousOrigin,origin,t);
                    var weaponShape = AbilityDefinitions.WeaponShape(d,from,s.direction,Mathf.Lerp(progress,next,t));
                    OverlapAttack(actor,actor.Key,s.activations,s.ability,weaponShape,s.pendingDamage,0,true,s.castModifier,definition:s.definition);
                }
                s.lastAnchor = origin;
                s.hasAnchor = true;
                return;
            }
            Vector3 center = origin+s.direction*d.forwardOffset;
            var shape = d.radial ? CombatShape.Cylinder(center,d.spec.radius,d.areaHeight) :
                CombatShape.Box(s.hasAnchor?s.lastAnchor:center,d.spec.halfExtents,Quaternion.LookRotation(s.direction,Vector3.up));
            if (!d.radial)
            {
                shape.end = center;
                shape.swept = s.hasAnchor;
            }
            OverlapAttack(actor,actor.Key,s.activations,s.ability,shape,s.pendingDamage,0,true,s.castModifier,definition:s.definition);
            s.lastAnchor = center;
            s.hasAnchor = true;
        }

    }
}
