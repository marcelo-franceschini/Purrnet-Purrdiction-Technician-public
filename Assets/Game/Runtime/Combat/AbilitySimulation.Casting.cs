using Unity.Profiling;
using UnityEngine;

namespace CapsuleGame.Combat
{
    public static partial class AbilitySimulation
    {
        // An active channel follows the aim and pays for a pulse on schedule, or ends.
        static void TickChannel(ref CombatState s, in CombatInput input, bool hasSample, ulong tick, Vector3 position, uint actorId)
        {
            if (s.phase != CastPhase.Channel)
                return;
            var definition = AbilityDefinitions.Get(s.ability,s.definition);
            if (definition.Delivery == AbilityDelivery.Area)
            {
                if (hasSample && input.validAim && ValidPlacement(position,input.point,definition.spec.range))
                    s.aim = input.point;
                if (tick > s.phaseUntil) Cancel(ref s,tick);
            }
            else if (tick - s.startTick >= (ulong)definition.spec.duration)
                Cancel(ref s, tick);
            else
            {
                if (hasSample && input.validAim)
                {
                    s.aim = input.point;
                    var desired = Direction(position,input.point);
                    s.direction = definition.turnDegrees > 0 ? Vector3.RotateTowards(s.direction,desired,definition.turnDegrees*Mathf.Deg2Rad/60f,0)
                        .normalized : desired;
                }
                if (tick >= s.nextPulse)
                {
                    var spec = AbilityDefinitions.Get(s.ability, s.definition).spec;
                    if (definition.Delivery == AbilityDelivery.Projectile && CombatWorld.Current &&
                        !CombatWorld.Current.Capacity(actorId,s.ability,s.definition))
                    {
                        Cancel(ref s,tick);
                        Reject(ref s,CombatFailure.Capacity);
                    }
                    else if (s.mana < spec.cost)
                        Cancel(ref s, tick);
                    else
                    {
                        s.mana -= spec.cost;
                        s.pending = true;
                        s.pulses++;
                        s.pendingDamage = spec.damage;
                        s.nextPulse = tick + (ulong)spec.pulse;
                    }
                }
            }
        }

        // A lunging windup sets this tick's displacement: the eased share of the lunge distance, along the cast direction.
        static void ApplyLunge(ref CombatState s, ulong tick)
        {
            if (s.phase != CastPhase.Windup)
                return;
            var definition = AbilityDefinitions.Get(s.ability,s.definition);
            if (definition.lungeDistance > 0)
            {
                float from = Mathf.Clamp01((tick-s.startTick)/(float)definition.spec.windup);
                float to = Mathf.Clamp01((tick-s.startTick+1)/(float)definition.spec.windup);
                s.skillDisplacement = s.direction*definition.lungeDistance*(AbilityDefinitions.MotionProgress(to)-AbilityDefinitions.MotionProgress(from));
            }
        }
        static bool Bufferable(CombatCommand command) => !AbilityDefinitions.Get(command.ability, command.definition).charged && command.ability != AbilityId
            .Channel;
        public static Vector3 Direction(Vector3 position, Vector3 surfacePoint)
        {
            Vector3 d = surfacePoint + Vector3.up - (position + Vector3.up);
            return d.sqrMagnitude > .0001f ? d.normalized : Vector3.forward;
        }
        static bool Start(ref CombatState s, CombatCommand c, ulong tick, Vector3 position, double lagTick, uint actorId)
        {
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.BeginCommand(actorId, c);
#endif
            if (CombatContract.Spell(c.ability) && tick < s.silenceUntil)
            {
                Reject(ref s, CombatFailure.Silenced);
                return false;
            }
            if (c.ability != s.equipped || AbilityDefinitions.Canonical(c.ability, c.definition) != AbilityDefinitions.Canonical(s.equipped, s
                .equippedDefinition))
            {
                Reject(ref s, CombatFailure.NotEquipped);
                return false;
            }
            var definition = AbilityDefinitions.Get(c.ability, c.definition);
            var spec = definition.spec;
            if (!definition.Allows(c.modifier))
            {
                Reject(ref s, CombatFailure.Malformed);
                return false;
            }
            if (tick < s.cooldowns.Get(c.ability))
            {
                Reject(ref s, CombatFailure.Cooldown);
                return false;
            }
            if (s.mana < spec.cost)
            {
                Reject(ref s, CombatFailure.Resource);
                return false;
            }
            if (CombatWorld.Current && CombatWorld.Current.predictionManager && !CombatWorld.Current.Capacity(actorId, c.ability, c.definition))
            {
                Reject(ref s, CombatFailure.Capacity);
                return false;
            }
            if (!c.validAim)
            {
                Reject(ref s, CombatFailure.Aim);
                return false;
            }
            if (definition.Placement && !ValidPlacement(position, c.point, spec.range))
            {
                Reject(ref s, CombatFailure.Placement);
                return false;
            }
            if (c.ability == AbilityId.Ray && !definition.announced)
            {
                lagTick = CombatWorld.Current && CombatWorld.Current.predictionManager ?
                    CombatWorld.Current.RayHistory(actorId, c.tick, tick) : ClampHistory(lagTick - (tick - c.tick), tick);
                if (!double.IsFinite(lagTick))
                {
                    Reject(ref s, CombatFailure.HistoryUnavailable);
                    return false;
                }
            }
            s.ClearVictims();
            s.hasAnchor = false;
            s.activations++;
            s.accepted.Add(c.ability);
            s.ability = c.ability;
            s.definition = c.definition;
            s.castModifier = c.modifier;
            s.startTick = tick;
            s.aim = c.point;
            s.direction = Direction(position, c.point);
            s.castOrigin = position + Vector3.up;
            s.lagTick = lagTick;
            s.lastFailure = CombatFailure.None;
#if CAPSULE_SMOKE_TESTS
            if(CombatWorld.Current&&CombatWorld.Current.predictionManager&&CombatWorld.Current.predictionManager.isServer)AuthorityAcceptanceAudit
                .Observe(actorId,s,c,tick);
#endif
            if (definition.charged)
            {
                s.phase = CastPhase.Charging;
                return true;
            }
            s.cooldowns.Set(c.ability, tick + (ulong)spec.cooldown);
            if (c.ability != AbilityId.Channel)
                s.mana -= spec.cost;
            if (c.ability == AbilityId.Channel && definition.Delivery == AbilityDelivery.Area)
            {
                s.phase = CastPhase.Windup;
                s.phaseUntil = tick+(ulong)spec.windup;
                return true;
            }
            switch (c.ability)
            {
                case AbilityId.Strike:
                    s.direction.y = 0;
                    s.direction = s.direction.sqrMagnitude > .0001f ? s.direction.normalized : Vector3.forward;
                    s.phase = CastPhase.Windup;
                    s.phaseUntil = tick + (ulong)spec.windup;
                    break;
                case AbilityId.GroundBox:
                    s.phase = CastPhase.Windup;
                    s.phaseUntil = tick + (ulong)spec.windup;
                    break;
                case AbilityId.Ray when definition.announced:
                    s.phase = CastPhase.Windup;
                    s.phaseUntil = tick + (ulong)spec.windup;
                    break;
                case AbilityId.Channel:
                    s.phase = CastPhase.Channel;
                    s.nextPulse = tick + (ulong)spec.pulse;
                    break;
                default:
                    s.pending = true;
                    s.pendingDamage = spec.damage;
                    s.phase = CastPhase.Recovery;
                    s.phaseUntil = tick + (ulong)spec.recovery;
                    break;
            }
            return true;
        }
        public static double ClampHistory(double requested, ulong current)
        {
            if (!double.IsFinite(requested))
                return double.NaN;
            double oldest = System.Math.Max(0, (double)current - CombatContract.MaxRewindSeconds * ControllerContract.TickRate);
            return System.Math.Max(oldest, System.Math.Min(current, requested));
        }
        static void ReleaseCharge(ref CombatState s, CombatCommand c, ulong tick, Vector3 position, uint actorId)
        {
            if (s.phase != CastPhase.Charging)
                return;
            ulong charge = tick - s.startTick;
            var definition = AbilityDefinitions.Get(s.ability, s.definition);
            var spec = definition.spec;
            if (charge < CombatContract.MinChargeTicks || !c.validAim || s.mana < spec.cost)
            {
                Cancel(ref s, tick, false);
                return;
            }
            if (CombatWorld.Current && CombatWorld.Current.predictionManager && !CombatWorld.Current.Capacity(actorId, s.ability, s.definition))
            {
                Cancel(ref s, tick, false);
                Reject(ref s, CombatFailure.Capacity);
                return;
            }
            s.mana -= spec.cost;
            s.cooldowns.Set(s.ability, tick + (ulong)spec.cooldown);
            s.aim = c.point;
            s.direction = Direction(position, c.point);
            float t = Mathf.Clamp01((charge - CombatContract.MinChargeTicks) / (float)(CombatContract.MaxChargeTicks - CombatContract.MinChargeTicks));
            s.pendingDamage = Mathf.RoundToInt(Mathf.Lerp(10, spec.damage, t));
            if (s.ability == AbilityId.Strike || definition.announced)
            {
                if (s.ability == AbilityId.Strike)
                {
                    s.direction.y = 0;
                    s.direction = s.direction.sqrMagnitude > .0001f ? s.direction.normalized : Vector3.forward;
                }
                s.castOrigin = position+Vector3.up;
                s.phase = CastPhase.Windup;
                s.phaseUntil = tick + (ulong)spec.windup;
            }
            else
            {
                s.pending = true;
                s.phase = CastPhase.Recovery;
                s.phaseUntil = tick + (ulong)spec.recovery;
            }
        }
    }
}
