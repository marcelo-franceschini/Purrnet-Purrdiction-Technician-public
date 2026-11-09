using UnityEngine;

namespace CapsuleGame.Combat
{
    // Tick/state logic only. Delivery queries are executed by CombatWorld after actor movement.
    public static class AbilitySimulation
    {
        public static void Reject(ref CombatState s, CombatFailure reason)
        {
            s.rejections++;
            s.lastFailure = reason;
#if CAPSULE_SMOKE_TESTS
            AuthorityIngressAudit.Rejected(reason);
            InputPipelineJournal.Rejected(reason, CombatWorld.Current && CombatWorld.Current.predictionManager ? CombatWorld.Current.predictionManager.localTickInContext : 0);
#endif
        }
        public static void Cancel(ref CombatState s, ulong tick, bool recovery = true)
        {
            bool channel = s.phase == CastPhase.Channel;
            s.pending = false;
            s.hasAnchor = false;
            s.hasBuffered = false;
            s.ClearVictims();
            s.phase = channel && recovery ? CastPhase.Recovery : CastPhase.Ready;
            s.phaseUntil = tick + (channel && recovery ? 6u : 0u);
            s.lastFailure = CombatFailure.Cancelled;
        }
        public static void Begin(ref CombatState s, CombatInput input, bool hasSample, ulong tick, Vector3 position,
            bool jump, bool dash, bool activeDash, double lagTick, uint actorId = 0)
        {
#if CAPSULE_SMOKE_TESTS
            InputPipelineJournal.ClearCommand();
#endif
            if (!s.initialized)
                s = CombatState.Initial();
            if (s.lifeStart == 0)
                s.lifeStart = tick;
            s.pending = false;
            if (s.slowUntil > 0 && tick >= s.slowUntil)
                s.slowUntil = 0;
            if (s.stunUntil > 0 && tick >= s.stunUntil)
                s.stunUntil = 0;
            if (s.silenceUntil > 0 && tick >= s.silenceUntil)
                s.silenceUntil = 0;
            s.missing = hasSample ? 0 : Mathf.Min(CombatContract.HoldGrace + 1, s.missing + 1);
            if (!s.Alive)
            {
                s.hasBuffered = false;
                return;
            }
            RechargeShield(ref s, tick);
            if (s.mana < CombatContract.Mana && ++s.regen >= CombatContract.RegenTicks)
            {
                s.mana++;
                s.regen = 0;
            }
            if (s.mana >= CombatContract.Mana)
                s.regen = 0;
            bool forcedCancel = jump || dash || tick < s.stunUntil;
            if (tick < s.stunUntil)
                s.hasBuffered = false;
            if (forcedCancel && (s.phase == CastPhase.Windup || s.phase == CastPhase.Active || s.phase == CastPhase.Channel || s.phase == CastPhase.Charging))
                Cancel(ref s, tick);
            if (tick < s.silenceUntil && CombatContract.Spell(s.ability) && (s.phase == CastPhase.Windup || s.phase == CastPhase.Channel || s.phase == CastPhase.Charging))
                Cancel(ref s, tick);
            if ((s.phase == CastPhase.Channel || s.phase == CastPhase.Charging) &&
                (s.missing > CombatContract.HoldGrace || tick - s.startTick >= (ulong)CombatContract.MaxHoldTicks))
                Cancel(ref s, tick);
            if (s.phase == CastPhase.Channel && hasSample && !input.channelHeld)
                Cancel(ref s, tick);
            if (s.phase == CastPhase.Recovery && tick >= s.phaseUntil)
            {
                s.phase = CastPhase.Ready;
                s.ClearVictims();
            }

            if (s.phase == CastPhase.Windup && tick >= s.phaseUntil)
            {
                var spec = CombatContract.Get(s.ability);
                if (s.ability == AbilityId.Strike)
                {
                    s.phase = CastPhase.Active;
                    s.phaseUntil = tick + (ulong)spec.active;
                    s.hasAnchor = false;
                }
                else if (s.ability == AbilityId.GroundBox)
                {
                    if (ValidPlacement(position, s.aim, spec.range))
                        s.pending = true;
                    else
                        Reject(ref s, CombatFailure.Placement);
                    s.phase = CastPhase.Ready;
                }
            }
            if (s.phase == CastPhase.Active && tick >= s.phaseUntil)
            {
                s.phase = CastPhase.Recovery;
                s.phaseUntil = tick + (ulong)CombatContract.Get(s.ability).recovery;
            }

            bool selected = false, released = false;
            CombatCommand command = default;
            if (hasSample)
            {
                input = CombatInput.Sanitize(input);
                for (int i = 0; i < input.count; i++)
                {
                    var c = input.Get(i);
#if CAPSULE_SMOKE_TESTS
                    InputPipelineJournal.BeginCommand(actorId, c);
#endif
                    bool modifierCommand = c.trigger == TriggerKind.SetModifier;
                    if ((int)c.trigger > 3 || !CombatContract.KnownModifier(c.modifier) ||
                        (modifierCommand ? c.ability != AbilityId.None : !CombatContract.Known(c.ability)))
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
                        if (s.equipped != c.ability)
                        {
                            s.equipped = c.ability;
                            s.hasBuffered = false;
                            if (s.phase == CastPhase.Channel || s.phase == CastPhase.Charging)
                                Cancel(ref s, tick);
                            selected = false;
                        }
                        continue;
                    }
                    if (c.ability != s.equipped)
                    {
                        Reject(ref s, CombatFailure.NotEquipped);
                        continue;
                    }
                    if (c.trigger == TriggerKind.Release)
                    {
                        if (c.ability == AbilityId.Charge)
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
            // A press/release captured in one input tick is shorter than minimum charge.
#if CAPSULE_SMOKE_TESTS
            InputPipelineJournal.ClearCommand();
            if (selected) InputPipelineJournal.BeginCommand(actorId, command);
#endif
            if (selected && released && command.ability == AbilityId.Charge)
            {
                selected = false;
                Reject(ref s, CombatFailure.Cancelled);
            }
            if (selected)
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
                    if (Bufferable(command.ability) && tick < deadline && deadline - tick <= CombatContract.BufferTicks)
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
                else if (Bufferable(command.ability) && s.phase == CastPhase.Recovery)
                {
                    s.buffered = command;
                    s.hasBuffered = true;
                }
                else
                    Reject(ref s, tick < s.stunUntil ? CombatFailure.Stunned : CombatFailure.Busy);
            }
            if (s.hasBuffered)
            {
                if (s.buffered.life != s.life || tick - s.buffered.tick > CombatContract.BufferTicks || CombatContract.Spell(s.buffered.ability) && tick < s.silenceUntil)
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
            if (s.phase == CastPhase.Charging && hasSample && !input.chargeHeld && !released)
                Cancel(ref s, tick, false);
#if CAPSULE_SMOKE_TESTS
            InputPipelineJournal.ClearCommand();
#endif
            if (s.phase == CastPhase.Channel)
            {
                if (tick - s.startTick >= (ulong)CombatContract.Get(AbilityId.Channel).duration)
                    Cancel(ref s, tick);
                else
                {
                    if (hasSample && input.validAim)
                    {
                        s.aim = input.point;
                        s.direction = Direction(position, input.point);
                    }
                    if (tick >= s.nextPulse)
                    {
                        var spec = CombatContract.Get(AbilityId.Channel);
                        if (s.mana < spec.cost)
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
        }
        static bool Bufferable(AbilityId id) => id == AbilityId.Strike || id == AbilityId.Bolt || id == AbilityId.Ray || id == AbilityId.GroundBox;
        public static Vector3 Direction(Vector3 position, Vector3 surfacePoint)
        {
            Vector3 d = surfacePoint + Vector3.up - (position + Vector3.up);
            return d.sqrMagnitude > .0001f ? d.normalized : Vector3.forward;
        }
        static bool Start(ref CombatState s, CombatCommand c, ulong tick, Vector3 position, double lagTick, uint actorId)
        {
#if CAPSULE_SMOKE_TESTS
            InputPipelineJournal.BeginCommand(actorId, c);
#endif
            if (CombatContract.Spell(c.ability) && tick < s.silenceUntil)
            {
                Reject(ref s, CombatFailure.Silenced);
                return false;
            }
            if (c.ability != s.equipped)
            {
                Reject(ref s, CombatFailure.NotEquipped);
                return false;
            }
            var spec = CombatContract.Get(c.ability);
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
            if (CombatWorld.Current && CombatWorld.Current.predictionManager && !CombatWorld.Current.Capacity(actorId, c.ability))
            {
                Reject(ref s, CombatFailure.Capacity);
                return false;
            }
            if (!c.validAim)
            {
                Reject(ref s, CombatFailure.Aim);
                return false;
            }
            if (c.ability == AbilityId.GroundBox && !ValidPlacement(position, c.point, spec.range))
            {
                Reject(ref s, CombatFailure.Placement);
                return false;
            }
            if (c.ability == AbilityId.Ray)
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
            s.castModifier = c.modifier;
            s.startTick = tick;
            s.aim = c.point;
            s.direction = Direction(position, c.point);
            s.lagTick = lagTick;
            s.lastFailure = CombatFailure.None;
#if CAPSULE_SMOKE_TESTS
            if(CombatWorld.Current&&CombatWorld.Current.predictionManager&&CombatWorld.Current.predictionManager.isServer)AuthorityAcceptanceAudit.Observe(actorId,s,c,tick);
#endif
            if (c.ability == AbilityId.Charge)
            {
                s.phase = CastPhase.Charging;
                return true;
            }
            s.cooldowns.Set(c.ability, tick + (ulong)spec.cooldown);
            if (c.ability != AbilityId.Channel)
                s.mana -= spec.cost;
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
            var spec = CombatContract.Get(AbilityId.Charge);
            if (charge < CombatContract.MinChargeTicks || !c.validAim || s.mana < spec.cost)
            {
                Cancel(ref s, tick, false);
                return;
            }
            if (CombatWorld.Current && CombatWorld.Current.predictionManager && !CombatWorld.Current.Capacity(actorId, AbilityId.Charge))
            {
                Cancel(ref s, tick, false);
                Reject(ref s, CombatFailure.Capacity);
                return;
            }
            s.mana -= spec.cost;
            s.cooldowns.Set(AbilityId.Charge, tick + (ulong)spec.cooldown);
            s.aim = c.point;
            s.direction = Direction(position, c.point);
            float t = Mathf.Clamp01((charge - CombatContract.MinChargeTicks) / (float)(CombatContract.MaxChargeTicks - CombatContract.MinChargeTicks));
            s.pendingDamage = Mathf.RoundToInt(Mathf.Lerp(10, spec.damage, t));
            s.pending = true;
            s.phase = CastPhase.Recovery;
            s.phaseUntil = tick + (ulong)spec.recovery;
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
            bool blocked = !s.Alive || tick < s.stunUntil;
            float scale = tick < s.slowUntil ? .5f : 1;
            if (s.phase == CastPhase.Channel || s.phase == CastPhase.Charging || s.ability == AbilityId.Strike && (s.phase == CastPhase.Windup || s.phase == CastPhase.Active))
                scale *= .5f;
            if (s.ability == AbilityId.GroundBox && s.phase == CastPhase.Windup)
                scale = 0;
            return new MovementConstraint { enabled = true, blockActions = blocked, speedScale = blocked ? 0 : scale, external = blocked ? Vector3.zero : s.external };
        }
        static void RechargeShield(ref CombatState s, ulong tick)
        {
            if (!s.hasShield || s.shield >= CombatContract.Shield || s.shieldRechargeAt == 0 || tick < s.shieldRechargeAt)
                return;
            int points = (int)System.Math.Min((ulong)(CombatContract.Shield - s.shield), 1 + (tick - s.shieldRechargeAt) / (ulong)CombatContract.ShieldPointTicks);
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
            uint consumed = s.consumed, life = unchecked(s.life + 1), activations = s.activations,
                rejected = s.rejections, hits = s.hits, pulses = s.pulses, dealt = s.damageDealt, received = s.damageReceived, deaths = s.deaths;
            s.Dispose();
            s = CombatState.Initial(hasShield);
            s.selectedModifier = modifier;
            s.equipped = equipped;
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
