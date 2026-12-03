using Unity.Profiling;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Tick/state logic only. Delivery queries are executed by CombatWorld after actor movement.
    public static partial class AbilitySimulation
    {
        public static void Reject(ref CombatState s, CombatFailure reason)
        {
            s.rejections++;
            s.lastFailure = reason;
#if CAPSULE_SMOKE_TESTS
            AuthorityIngressAudit.Rejected(reason);
#endif
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.Rejected(reason, CombatWorld.Current && CombatWorld.Current.predictionManager ? CombatWorld.Current.predictionManager
                .localTickInContext : 0);
#endif
        }
        public static void Cancel(ref CombatState s, ulong tick, bool recovery = true)
        {
            bool channel = s.phase == CastPhase.Channel;
            s.pending = false;
            s.hasAnchor = false;
            s.hasBuffered = false;
            s.skillDisplacement = Vector3.zero;
            s.ClearVictims();
            s.phase = channel && recovery ? CastPhase.Recovery : CastPhase.Ready;
            s.phaseUntil = tick + (channel && recovery ? 6u : 0u);
            s.lastFailure = CombatFailure.Cancelled;
        }
        static readonly ProfilerMarker BeginMarker = new ProfilerMarker("AbilitySimulation.Begin");

        // One tick of the ability state machine. The phases below run in this exact order; every one of them reads
        // the state the previous one left, so reordering changes behaviour (the golden master will notice).
        public static void Begin(ref CombatState s, CombatInput input, bool hasSample, ulong tick, Vector3 position,
            bool jump, bool dash, bool activeDash, double lagTick, uint actorId = 0)
        {
            using var beginScope = BeginMarker.Auto();
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.ClearCommand();
#endif
            if (!BeginTick(ref s, hasSample, tick))
                return;
            Regenerate(ref s, tick);
            bool forcedCancel = jump || dash || tick < s.stunUntil;
            // Interruptions read the input as delivered (before it is sanitized below).
            ApplyInterruptions(ref s, input, hasSample, forcedCancel, tick);
            AdvanceCastPhase(ref s, tick, position);

            if (hasSample)
                input = CombatInput.Sanitize(input);
            ReadCommands(ref s, input, hasSample, tick, position, actorId, out bool selected, out bool released, out CombatCommand command);
            // A press/release captured in one input tick is shorter than minimum charge.
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.ClearCommand();
            if (selected) InputPipelineJournal.BeginCommand(actorId, command);
#endif
            if (selected && released && AbilityDefinitions.Get(command.ability, command.definition).charged)
            {
                selected = false;
                Reject(ref s, CombatFailure.Cancelled);
            }
            if (selected)
                ResolveSelection(ref s, command, tick, position, lagTick, actorId, activeDash, forcedCancel);
            StartBuffered(ref s, selected, tick, position, lagTick, actorId, activeDash, forcedCancel);
            if (s.phase == CastPhase.Charging && hasSample && !input.chargeHeld && !released)
                Cancel(ref s, tick, false);
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.ClearCommand();
#endif
            TickChannel(ref s, input, hasSample, tick, position, actorId);
            ApplyLunge(ref s, tick);
        }

        // Initializes a fresh state, resets pending and displacement, expires finished statuses
        // and counts missing samples; false while dead.
        static bool BeginTick(ref CombatState s, bool hasSample, ulong tick)
        {
            if (!s.initialized)
                s = CombatState.Initial();
            if (s.lifeStart == 0)
                s.lifeStart = tick;
            s.pending = false;
            s.skillDisplacement = Vector3.zero;
            if (s.slowUntil > 0 && tick >= s.slowUntil)
                s.slowUntil = 0;
            if (s.stunUntil > 0 && tick >= s.stunUntil)
                s.stunUntil = 0;
            if (s.silenceUntil > 0 && tick >= s.silenceUntil)
                s.silenceUntil = 0;
            if (s.bindUntil > 0 && tick >= s.bindUntil)
                s.bindUntil = 0;
            s.missing = hasSample ? 0 : Mathf.Min(CombatContract.HoldGrace + 1, s.missing + 1);
            if (!s.Alive)
            {
                s.hasBuffered = false;
                return false;
            }
            return true;
        }

        static void Regenerate(ref CombatState s, ulong tick)
        {
            RechargeShield(ref s, tick);
            if (s.mana < CombatContract.Mana && ++s.regen >= CombatContract.RegenTicks)
            {
                s.mana++;
                s.regen = 0;
            }
            if (s.mana >= CombatContract.Mana)
                s.regen = 0;
        }

        // Stun, dash, jump, silence, a lost hold and a released channel all cancel the current cast.
        static void ApplyInterruptions(ref CombatState s, in CombatInput input, bool hasSample, bool forcedCancel, ulong tick)
        {
            if (tick < s.stunUntil)
                s.hasBuffered = false;
            if (forcedCancel && (s.phase == CastPhase.Windup || s.phase == CastPhase.Active || s.phase == CastPhase.Channel || s.phase == CastPhase.Charging))
                Cancel(ref s, tick);
            if (tick < s.silenceUntil && CombatContract.Spell(s.ability) && (s.phase == CastPhase.Windup || s.phase == CastPhase.Channel || s.phase == CastPhase
                .Charging))
                Cancel(ref s, tick);
            var heldDefinition = CombatContract.Primary(s.ability) ? AbilityDefinitions.Get(s.ability,s.definition) : default;
            bool sustainedWindup = s.phase == CastPhase.Windup && heldDefinition.Area == AreaMode.Sustained;
            if ((s.phase == CastPhase.Channel || s.phase == CastPhase.Charging || sustainedWindup) &&
                (s.missing > CombatContract.HoldGrace || tick - s.startTick >= (ulong)heldDefinition.HoldLimit))
                Cancel(ref s, tick);
            if ((s.phase == CastPhase.Channel || sustainedWindup) && hasSample && !input.channelHeld)
                Cancel(ref s, tick);
        }

        // Recovery ends, a finished windup resolves (Strike turns active, area placement, announced hit),
        // an active cast starts recovering.
        static void AdvanceCastPhase(ref CombatState s, ulong tick, Vector3 position)
        {
            if (s.phase == CastPhase.Recovery && tick >= s.phaseUntil)
            {
                s.phase = CastPhase.Ready;
                s.ClearVictims();
            }

            if (s.phase == CastPhase.Windup && tick >= s.phaseUntil)
            {
                var definition = AbilityDefinitions.Get(s.ability, s.definition);
                var spec = definition.spec;
                if (s.ability == AbilityId.Strike)
                {
                    s.phase = CastPhase.Active;
                    s.phaseUntil = tick + (ulong)spec.active;
                    s.hasAnchor = false;
                    if (!definition.charged) s.pendingDamage = spec.damage;
                }
                else if (definition.Delivery == AbilityDelivery.Area)
                {
                    if (ValidPlacement(position, s.aim, spec.range))
                    {
                        s.pending = true;
                        s.phase = s.ability == AbilityId.Channel ? CastPhase.Channel : CastPhase.Ready;
                        if (s.phase == CastPhase.Channel) s.phaseUntil = tick+(ulong)(definition.warningTicks+spec.duration);
                    }
                    else
                    {
                        Reject(ref s, CombatFailure.Placement);
                        s.phase = CastPhase.Ready;
                    }
                }
                else if (definition.announced)
                {
                    s.pending = true;
                    if (!definition.charged) s.pendingDamage = spec.damage;
                    s.phase = CastPhase.Recovery;
                    s.phaseUntil = tick + (ulong)spec.recovery;
                }
            }
            if (s.phase == CastPhase.Active && tick >= s.phaseUntil)
            {
                s.phase = CastPhase.Recovery;
                s.phaseUntil = tick + (ulong)AbilityDefinitions.Get(s.ability, s.definition).spec.recovery;
            }
        }

        // Validates and orders the delivered commands. At most one weapon press survives as `command`.
        static void ReadCommands(ref CombatState s, in CombatInput input, bool hasSample, ulong tick, Vector3 position, uint actorId,
            out bool selected, out bool released, out CombatCommand command)
        {
            selected = false;
            released = false;
            command = default;
            if (!hasSample)
                return;
            for (int i = 0; i < input.count; i++)
            {
                var c = input.Get(i);
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
                InputPipelineJournal.BeginCommand(actorId, c);
#endif
                bool modifierCommand = c.trigger == TriggerKind.SetModifier;
                if ((int)c.trigger > 3 || !CombatContract.KnownModifier(c.modifier) ||
                    (modifierCommand ? c.ability != AbilityId.None || c.definition != AbilityDefinitionId.None :
                        !AbilityDefinitions.Known(c.ability, c.definition)))
                {
                    Reject(ref s, CombatFailure.Malformed);
                    continue;
                }
                uint behind = unchecked(s.consumed - c.sequence);
                if (c.life == s.life && c.tick <= tick && tick - c.tick <= CombatContract.BufferTicks && behind <= ControllerContract.MaxActionAdvance)
                    continue; // Recent delivery repeats are intentionally inert, including previously rejected requests.
                if (!CapsuleSimulation.ConsumeAction(c.sequence, ref s.consumed))
                {
                    Reject(ref s, CombatFailure.Sequence);
                    continue;
                }
                if (c.life != s.life)
                {
                    Reject(ref s, CombatFailure.Lifetime);
                    continue;
                }
                if (c.tick > tick || tick - c.tick > CombatContract.BufferTicks)
                {
                    Reject(ref s, CombatFailure.Expired);
                    continue;
                }
                if (modifierCommand)
                {
                    if (!AbilityDefinitions.Get(s.equipped, s.equippedDefinition).Allows(c.modifier))
                    {
                        Reject(ref s, CombatFailure.Malformed);
                        continue;
                    }
                    s.selectedModifier = c.modifier;
                    continue;
                }
                if (c.trigger == TriggerKind.Equip)
                {
                    if (!CombatContract.Primary(c.ability))
                    {
                        Reject(ref s, CombatFailure.Malformed);
                        continue;
                    }
                    if (s.equipped != c.ability || AbilityDefinitions.Canonical(s.equipped, s.equippedDefinition) != AbilityDefinitions.Canonical(c.ability, c
                        .definition))
                    {
                        s.equipped = c.ability;
                        s.equippedDefinition = c.definition;
                        // Preserve a valid modifier selection across equipment changes.
                        if (!AbilityDefinitions.Get(c.ability, c.definition).Allows(s.selectedModifier))
                            s.selectedModifier = ModifierId.None;
                        s.hasBuffered = false;
                        if (s.phase == CastPhase.Channel || s.phase == CastPhase.Charging)
                            Cancel(ref s, tick);
                        selected = false;
                    }
                    continue;
                }
                if (c.ability != s.equipped || AbilityDefinitions.Canonical(c.ability, c.definition) != AbilityDefinitions.Canonical(s.equipped, s
                    .equippedDefinition))
                {
                    Reject(ref s, CombatFailure.NotEquipped);
                    continue;
                }
                if (c.trigger == TriggerKind.Release)
                {
                    if (AbilityDefinitions.Get(c.ability, c.definition).charged)
                    {
                        released = true;
                        ReleaseCharge(ref s, c, tick, position, actorId);
                    }
                    else
                        Reject(ref s, CombatFailure.Malformed);
                    continue;
                }
                // Freeze the server's ordered selection, never the client's claimed payload.
                c.modifier = s.selectedModifier;
                command = c;
                selected = true;
            }
        }

        // The selected press starts now, waits in the buffer, or is refused (stun, silence, busy).
        static void ResolveSelection(ref CombatState s, in CombatCommand command, ulong tick, Vector3 position, double lagTick, uint actorId,
            bool activeDash, bool forcedCancel)
        {
            if (tick < s.stunUntil)
            {
                s.hasBuffered = false;
                Reject(ref s, CombatFailure.Stunned);
            }
            else if (CombatContract.Spell(command.ability) && tick < s.silenceUntil)
            {
                s.hasBuffered = false;
                Reject(ref s, CombatFailure.Silenced);
            }
            else if (s.phase == CastPhase.Ready && !s.pending && !activeDash && !forcedCancel)
            {
                ulong deadline = s.cooldowns.Get(command.ability);
                if (Bufferable(command) && tick < deadline && deadline - tick <= CombatContract.BufferTicks)
                {
                    s.buffered = command;
                    s.hasBuffered = true;
                }
                else
                {
                    s.hasBuffered = false;
                    Start(ref s, command, tick, position, lagTick, actorId);
                }
            }
            else if (Bufferable(command) && s.phase == CastPhase.Recovery)
            {
                s.buffered = command;
                s.hasBuffered = true;
            }
            else
                Reject(ref s, tick < s.stunUntil ? CombatFailure.Stunned : CombatFailure.Busy);
        }

        // A buffered press expires, or starts as soon as the cooldown allows.
        static void StartBuffered(ref CombatState s, bool selected, ulong tick, Vector3 position, double lagTick, uint actorId,
            bool activeDash, bool forcedCancel)
        {
            if (!s.hasBuffered)
                return;
            if (s.buffered.life != s.life || tick - s.buffered.tick > CombatContract.BufferTicks || CombatContract.Spell(s.buffered.ability) && tick < s
                .silenceUntil)
                s.hasBuffered = false;
            else if (!selected && s.phase == CastPhase.Ready && !s.pending && !activeDash && !forcedCancel)
            {
                ulong deadline = s.cooldowns.Get(s.buffered.ability);
                if (tick >= deadline || deadline - tick > CombatContract.BufferTicks)
                {
                    var c = s.buffered;
                    s.hasBuffered = false;
                    Start(ref s, c, tick, position, lagTick, actorId);
                }
            }
        }

        public static bool ValidPlacement(Vector3 position, Vector3 point, float range)
        {
            if (!CombatContract.Finite(point) || (point - position).sqrMagnitude > range * range)
                return false;
            if (!Physics.Raycast(point + Vector3.up * .5f, Vector3.down, out var surface, 1, ControllerContract.WorldMask, QueryTriggerInteraction.Ignore) ||
                surface.normal.y < Mathf.Cos(ControllerContract.SlopeLimit * Mathf.Deg2Rad) || Vector3.Distance(surface.point, point) > .15f)
                return false;
            Vector3 delta = point - position;
            return !Physics.Raycast(position + Vector3.up, delta.normalized, delta.magnitude, ControllerContract.WorldMask, QueryTriggerInteraction.Ignore);
        }
        public static MovementConstraint Movement(in CombatState s, ulong tick)
        {
            bool blocked = !s.Alive || tick < s.stunUntil || tick < s.bindUntil;
            Vector3 facing = Vector3.zero;
            float scale = tick < s.slowUntil ? .5f : 1;
            if (s.phase == CastPhase.Channel || s.phase == CastPhase.Charging || s.ability == AbilityId.Strike && (s.phase == CastPhase.Windup || s
                .phase == CastPhase.Active))
                scale *= .5f;
            if (s.ability == AbilityId.GroundBox && s.phase == CastPhase.Windup)
                scale = 0;
            if (s.ability == AbilityId.Ray && s.phase == CastPhase.Windup && AbilityDefinitions.Get(s.ability, s.definition).announced)
                scale = 0;
            if (s.phase == CastPhase.Windup && CombatContract.Primary(s.ability))
            {
                var definition = AbilityDefinitions.Get(s.ability,s.definition);
                if (definition.lungeDistance > 0 || definition.Delivery == AbilityDelivery.Area) scale = 0;
                if (definition.lungeDistance > 0) facing = s.direction;
            }
            return new MovementConstraint { enabled = true, blockActions = blocked, speedScale = blocked ? 0 : scale, external = blocked ? Vector3.zero : s
                .external,
                skillDisplacement = blocked ? Vector3.zero : s.skillDisplacement, facing = blocked ? Vector3.zero : facing };
        }
        static void RechargeShield(ref CombatState s, ulong tick)
        {
            if (!s.hasShield || s.shield >= CombatContract.Shield || s.shieldRechargeAt == 0 || tick < s.shieldRechargeAt)
                return;
            int points = (int)System.Math.Min((ulong)(CombatContract.Shield - s.shield), 1 + (tick - s.shieldRechargeAt) / (ulong)CombatContract
                .ShieldPointTicks);
            s.shield += points;
            s.shieldRechargeAt = s.shield == CombatContract.Shield ? 0 : s.shieldRechargeAt + (ulong)(points * CombatContract.ShieldPointTicks);
        }
        public static bool Respawn(ref CombatState s, ulong tick)
        {
            if (s.Alive || s.respawnAt == 0 || tick < s.respawnAt)
                return false;
            bool hasShield = s.hasShield;
            var modifier = s.selectedModifier;
            var cooldowns = s.cooldowns;
            var accepted = s.accepted;
            var equipped = s.equipped;
            var equippedDefinition = s.equippedDefinition;
            uint consumed = s.consumed, life = unchecked(s.life + 1), activations = s.activations,
                rejected = s.rejections, hits = s.hits, pulses = s.pulses, dealt = s.damageDealt, received = s.damageReceived, deaths = s.deaths;
            s.Dispose();
            s = CombatState.Initial(hasShield);
            s.selectedModifier = modifier;
            s.equipped = equipped;
            s.equippedDefinition = equippedDefinition;
            s.cooldowns = cooldowns;
            s.accepted = accepted;
            s.consumed = consumed;
            s.life = life;
            s.lifeStart = tick;
            s.activations = activations;
            s.rejections = rejected;
            s.hits = hits;
            s.pulses = pulses;
            s.damageDealt = dealt;
            s.damageReceived = received;
            s.deaths = deaths;
            return true;
        }
    }
}
