using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class GoldenMasterChecks
{
    // ---- combat state machine ---------------------------------------------------------------------------------

    static string RunCombatFuzz(ulong seed)
    {
        var rng = new Rng(seed);
        var chain = new Chain();
        var state = CombatState.Initial(seed % 2 == 0);
        var origin = new Vector3(-15, .04f, -12);
        uint sequence = 1;
        var phases = new int[6];
        bool channelHeld = false, chargeHeld = false;
        int respawns = 0, pending = 0;
        for (int i = 0; i < CombatTicks; i++)
        {
            ulong tick = 1000UL + (ulong)i;
            Vector3 position = origin + new Vector3(rng.Range(-8f, 8f), 0, rng.Range(-8f, 8f));
            CombatInput input = BuildInput(rng, ref sequence, state, tick, origin, ref channelHeld, ref chargeHeld);
            input = CombatInput.Sanitize(input);
            bool hasSample = rng.Chance(97);
            bool jump = rng.Chance(5), dash = rng.Chance(5), activeDash = rng.Chance(5);
            double lag = Math.Max(0, (double)tick - 3 + rng.Range(-1f, 1f));
            ApplyEnvironment(rng, ref state, tick);
            AbilitySimulation.Begin(ref state, input, hasSample, tick, position, jump, dash, activeDash, lag, (uint)rng.Next(0, 4));
            if (!state.Alive && AbilitySimulation.Respawn(ref state, tick)) respawns++;
            var constraint = AbilitySimulation.Movement(in state, tick);
            chain.Add(state);
            chain.Add(constraint);
            if (state.pending) pending++;
            phases[(int)state.phase]++;
        }
        for (int p = 0; p < phases.Length; p++) PhaseCoverage[p] += phases[p];
        if (state.activations < MinimumActivations)
        {
            throw new InvalidOperationException("Golden fuzz seed " + seed + " exercises too little (activations " + state.activations +
                ", ticks per phase " + string.Join("/", phases) + "); the golden master would not protect the state machine.");
        }
        return chain.Hex() + " respawns=" + respawns + " pending=" + pending + " phases=" + string.Join("/", phases) +
               " activations=" + state.activations + " rejections=" + state.rejections + " hits=" + state.hits + " life=" + state.life;
    }

    // Mostly legal traffic (press the equipped weapon, equip, set a modifier, release) so the accept paths are
    // exercised, plus a minority of hostile commands: replays, stale or future ticks, wrong life, junk enums, NaN aim.
    static CombatInput BuildInput(Rng rng, ref uint sequence, in CombatState state, ulong tick, Vector3 origin, ref bool channelHeld, ref bool chargeHeld)
    {
        if (rng.Chance(8)) channelHeld = !channelHeld;
        if (rng.Chance(6)) chargeHeld = !chargeHeld;
        var input = new CombatInput
        {
            count = (byte)(rng.Chance(6) ? rng.Next(3, 6) : rng.Next(0, 3)),
            channelHeld = channelHeld,
            chargeHeld = chargeHeld,
            validAim = rng.Chance(95),
            point = origin + new Vector3(rng.Range(-6f, 6f), 0, rng.Range(-6f, 6f))
        };
        for (int c = 0; c < Math.Min((int)input.count, 4); c++)
        {
            int roll = rng.Next(0, 100);
            var command = new CombatCommand
            {
                life = state.life,
                tick = (ulong)Math.Max(0, (long)tick - (rng.Chance(6) ? rng.Next((int)CombatContract.BufferTicks - 1, (int)CombatContract.BufferTicks + 3) : rng
                    .Next(0, 3))),
                ability = state.equipped == AbilityId.None ? AbilityId.Bolt : state.equipped,
                trigger = TriggerKind.Press,
                point = origin + new Vector3(rng.Range(-6f, 6f), 0, rng.Range(-6f, 6f)),
                validAim = true
            };
            if (roll < 55) command.sequence = sequence++;
            else if (roll < 68)
            {
                command.sequence = sequence++;
                command.trigger = TriggerKind.Equip;
                command.ability = (AbilityId)rng.Next(1, 7);
            }
            else if (roll < 76)
            {
                command.sequence = sequence++;
                command.trigger = TriggerKind.SetModifier;
                command.modifier = (ModifierId)rng.Next(0, 5);
            }
            else if (roll < 84)
            {
                command.sequence = sequence++;
                command.trigger = TriggerKind.Release;
            }
            else
            {
                // Hostile: nothing here advances the legal sequence counter.
                command.sequence = roll < 88 ? sequence - 1 : roll < 92 ? (uint)rng.Next(0, 5000) : uint.MaxValue - (uint)rng.Next(0, 3);
                if (rng.Chance(30)) command.life = state.life + (uint)rng.Next(1, 3);
                if (rng.Chance(30)) command.tick = (ulong)Math.Max(0, (long)tick - rng.Next(7, 20));
                if (rng.Chance(20)) command.tick = tick + (ulong)rng.Next(1, 5);
                if (rng.Chance(15)) command.ability = (AbilityId)255;
                if (rng.Chance(10)) command.trigger = (TriggerKind)9;
                if (rng.Chance(10)) command.modifier = (ModifierId)77;
                if (rng.Chance(10)) command.point.x = float.NaN;
                command.validAim = rng.Chance(90);
            }
            input.Set(c, command);
        }
        return input;
    }

    // A batch with too many commands is neutralized by Sanitize, but the channel-release check must still read the
    // input as delivered. Rare in the fuzz, so it is scripted: equip Channel, hold it, then send an oversized batch
    // with the button released. Expected: the channel ends on that tick.
    static string RunOversizedBatchWhileChanneling()
    {
        var chain = new Chain();
        var state = CombatState.Initial(false);
        var position = new Vector3(-15, .04f, -12);
        var aim = position + Vector3.forward * 5;
        CombatInput Single(TriggerKind trigger, AbilityId ability, uint sequence, ulong tick, bool channelHeld) => new CombatInput
        {
            count = 1, channelHeld = channelHeld, validAim = true, point = aim,
            a = new CombatCommand { sequence = sequence, life = 1, tick = tick, ability = ability, trigger = trigger, point = aim, validAim = true }
        };
        ulong at = 1000;
        AbilitySimulation.Begin(ref state, Single(TriggerKind.Equip, AbilityId.Channel, 1, at, false), true, at, position, false, false, false, at - 3);
        chain.Add(state);
        at++;
        AbilitySimulation.Begin(ref state, Single(TriggerKind.Press, AbilityId.Channel, 2, at, true), true, at, position, false, false, false, at - 3);
        chain.Add(state);
        for (int i = 0; i < 5; i++)
        {
            at++;
            AbilitySimulation.Begin(ref state, new CombatInput { channelHeld = true, validAim = true, point = aim }, true, at, position, false, false, false,
                at - 3);
            chain.Add(state);
        }
        bool channelingBefore = state.phase == CastPhase.Channel;
        at++;
        var oversized = new CombatInput { count = (byte)(CombatContract.MaxCommands + 1), channelHeld = false, validAim = true, point = aim };
        AbilitySimulation.Begin(ref state, oversized, true, at, position, false, false, false, at - 3);
        chain.Add(state);
        if (!channelingBefore || state.phase == CastPhase.Channel)
            throw new InvalidOperationException("Scripted channel scenario no longer ends the channel on the oversized released batch.");
        return chain.Hex() + " phaseAfter=" + state.phase + " pulses=" + state.pulses;
    }

    // Damage, crowd control and death arrive from outside the ability state machine in the real game.
    static void ApplyEnvironment(Rng rng, ref CombatState state, ulong tick)
    {
        if (!state.initialized) return;
        if (rng.Next(0, 1000) < 3) state.health -= rng.Next(1, 61);
        if (rng.Next(0, 1000) < 20)
        {
            uint n = (uint)rng.Next(1, 30);
            state.hits++;
            state.pulses++;
            state.damageDealt += n;
            state.damageReceived += n / 2;
        }
        if (state.health <= 0 && state.respawnAt == 0)
        {
            state.respawnAt = tick + (ulong)rng.Next(3, 30);
            state.deaths++; // CombatEffects counts the death when health reaches zero.
        }
        if (rng.Chance(1)) state.slowUntil = tick + (ulong)rng.Next(5, 40);
        if (rng.Chance(1)) state.stunUntil = tick + (ulong)rng.Next(3, 20);
        if (rng.Chance(1)) state.silenceUntil = tick + (ulong)rng.Next(3, 30);
        if (rng.Chance(1)) state.mana = rng.Next(0, CombatContract.Mana + 1);
        if (state.hasShield && rng.Next(0, 1000) < 6)
        {
            state.shield = Math.Max(0, state.shield - rng.Next(1, 20));
            state.shieldRechargeAt = tick + (ulong)rng.Next(5, 60);
        }
    }

    // GC.GetAllocatedBytesForCurrentThread is not reliable on Unity's Mono, so the heap delta and the number of
    // collections around a long loop are used instead. A clean loop reports 0; any per-call allocation reports >= 1 MiB.
    static long MeasureCombatAllocation()
    {
        var state = CombatState.Initial(true);
        var command = new CombatCommand { sequence = 1, life = 1, tick = 1000, ability = AbilityId.Bolt, point = new Vector3(-15, .04f, -7), validAim = true };
        var input = new CombatInput { count = 1, a = command, validAim = true };
        var position = new Vector3(-15, .04f, -12);
        for (int warm = 0; warm < 2000; warm++)
        {
            input.a.sequence = (uint)(warm + 2);
            AbilitySimulation.Begin(ref state, input, true, 1001UL + (ulong)warm, position, false, false, false, 998 + warm);
        }
        GC.Collect();
        int collections = GC.CollectionCount(0);
        long before = GC.GetTotalMemory(false);
        for (int i = 0; i < AllocationCalls; i++)
        {
            input.a.sequence = (uint)(i + 5000);
            input.a.tick = 4000UL + (ulong)i;
            AbilitySimulation.Begin(ref state, input, true, 4000UL + (ulong)i, position, false, false, false, 3998 + i);
        }
        long grown = GC.GetTotalMemory(false) - before;
        long observed = Math.Max(0, grown);
        if (GC.CollectionCount(0) > collections) observed = Math.Max(observed, 1 << 20);
        return observed < AllocationNoiseBytes ? 0 : observed;
    }

    // The movement query is read for every actor on every tick. The returned sum keeps the calls observable.
    static float _movementSink;

    static long MeasureMovementAllocation()
    {
        var state = CombatState.Initial(true);
        var command = new CombatCommand { sequence = 1, life = 1, tick = 1000, ability = AbilityId.Bolt, point = new Vector3(-15, .04f, -7), validAim = true };
        var input = new CombatInput { count = 1, a = command, validAim = true };
        AbilitySimulation.Begin(ref state, input, true, 1001UL, new Vector3(-15, .04f, -12), false, false, false, 998);
        float sum = 0;
        for (int warm = 0; warm < 2000; warm++)
        {
            sum += AbilitySimulation.Movement(in state, 1001UL + (ulong)warm).speedScale;
        }
        GC.Collect();
        int collections = GC.CollectionCount(0);
        long before = GC.GetTotalMemory(false);
        for (int i = 0; i < AllocationCalls; i++)
        {
            sum += AbilitySimulation.Movement(in state, 1001UL + (ulong)(i & 3)).speedScale;
        }
        long grown = GC.GetTotalMemory(false) - before;
        _movementSink = sum;
        long observed = Math.Max(0, grown);
        if (GC.CollectionCount(0) > collections) observed = Math.Max(observed, 1 << 20);
        return observed < AllocationNoiseBytes ? 0 : observed;
    }

    // Once per fixed tick per player: CapsuleSimulation.Step on the real CharacterController, with the same SyncTransforms as RunMotor.
    static long MeasureMotorAllocation(CharacterController controller, GameObject go)
    {
        var start = new Vector3(-15, .04f, -12);
        controller.enabled = false;
        go.transform.position = start;
        controller.enabled = true;
        Physics.SyncTransforms();
        var state = new CapsuleMotor.MoveState { spawn = start, facing = Vector3.forward };
        var input = new CapsuleMotor.MoveInput { move = new Vector2(.3f, 1), run = true, hasSample = true };
        for (int warm = 0; warm < 500; warm++)
        {
            CapsuleSimulation.Step(controller, input, ref state, 1f / 60, 1, default);
            Physics.SyncTransforms();
        }
        GC.Collect();
        int collections = GC.CollectionCount(0);
        long before = GC.GetTotalMemory(false);
        for (int i = 0; i < MotorAllocationCalls; i++)
        {
            CapsuleSimulation.Step(controller, input, ref state, 1f / 60, 1, default);
            Physics.SyncTransforms();
        }
        long grown = GC.GetTotalMemory(false) - before;
        long observed = Math.Max(0, grown);
        if (GC.CollectionCount(0) > collections) observed = Math.Max(observed, 1 << 20);
        return observed < AllocationNoiseBytes ? 0 : observed;
    }

    // Exhaustive boundary table of the action-sequence window, and a differential check against ConsumeAction.
    static string CollectFreshAction()
    {
        var chain = new Chain();
        uint[] consumedValues = { 0, 1, 5, uint.MaxValue - 1, uint.MaxValue };
        uint[] advances = { 0, 1, 2, ControllerContract.MaxActionAdvance - 1, ControllerContract.MaxActionAdvance,
            ControllerContract.MaxActionAdvance + 1, ControllerContract.MaxActionAdvance + 2, uint.MaxValue, uint.MaxValue - 1 };
        int fresh = 0;
        foreach (uint consumed in consumedValues)
        {
            foreach (uint advance in advances)
            {
                uint sequence = unchecked(consumed + advance);
                bool isFresh = CapsuleSimulation.IsFreshAction(sequence, consumed);
                uint copy = consumed;
                bool consumedNow = CapsuleSimulation.ConsumeAction(sequence, ref copy);
                // Independent truth: the original formula, written out by hand for this table (advance is exact by construction).
                bool expected = advance != 0 && advance <= ControllerContract.MaxActionAdvance;
                if (isFresh != expected || isFresh != consumedNow || (consumedNow && copy != sequence) || (!consumedNow && copy != consumed))
                    throw new InvalidOperationException("IsFreshAction and ConsumeAction disagree for " + consumed + " + " + advance);
                chain.Add(expected);
                if (expected) fresh++;
            }
        }
        return chain.Hex() + " fresh=" + fresh;
    }

    // ---- ability examples and lunge ---------------------------------------------------------------------------

    // The example definitions and the lunge are outside the reference catalogue used by the fuzz, so they are measured under
    // their own install. The reference defaults are restored in every case.
    static void CollectExamples(IDictionary<string, string> into)
    {
        var profile = ScriptableObject.CreateInstance<AbilityCatalogue>();
        try
        {
            profile.definitions = CombatContract.Defaults();
            profile.includeExamples = true;
            CombatContract.Install(profile);
            into["ability.examples.identity"] = CombatContract.Identity;
            into["ability.examples.count"] = AbilityDefinitions.Count.ToString();
            into["ability.lunge.scripted"] = RunLungeScenario();
        }
        finally
        {
            CombatContract.ResetDefaults();
            UnityEngine.Object.DestroyImmediate(profile);
        }
    }

    // A committed lunge: its windup sets the displacement on every tick it runs, so the shares add up to the lunge distance.
    static string RunLungeScenario()
    {
        var chain = new Chain();
        var definition = AbilityDefinitions.Get(AbilityDefinitionId.LungeThrust);
        var state = CombatState.Initial();
        state.equipped = definition.spec.id;
        state.equippedDefinition = definition.key;
        var position = new Vector3(-15, .04f, -12);
        var aim = position + Vector3.forward * 5;
        var press = new CombatInput
        {
            count = 1, validAim = true, point = aim,
            a = new CombatCommand
            {
                ability = definition.spec.id, definition = definition.key, sequence = 1, life = 1, tick = 100,
                trigger = TriggerKind.Press, validAim = true, point = aim
            }
        };
        float displacement = 0;
        int windupTicks = 0;
        for (ulong tick = 100; tick < 160; tick++)
        {
            AbilitySimulation.Begin(ref state, tick == 100 ? press : default, true, tick, position, false, false, false, tick - 3);
            var constraint = AbilitySimulation.Movement(in state, tick);
            if (state.phase == CastPhase.Windup) windupTicks++;
            displacement += constraint.skillDisplacement.magnitude;
            chain.Add(state);
            chain.Add(constraint);
        }
        if (Math.Abs(displacement - definition.lungeDistance) > .001f)
            throw new InvalidOperationException("Scripted lunge moved " + displacement + " m, expected " + definition.lungeDistance + " m.");
        return chain.Hex() + " displacement=" + displacement.ToString("R", CultureInfo.InvariantCulture) + " windupTicks=" + windupTicks +
               " phaseEnd=" + state.phase;
    }
}
