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

/// <summary>
/// Golden master of the deterministic simulation core. Seeded scripted inputs drive CapsuleSimulation.Step and
/// AbilitySimulation.Begin; the SHA-256 chain of the full state after every tick, the wire schema of every network
/// struct, the contract fingerprints, the example ability definitions, a scripted lunge and the hot-path allocation are compared
/// with Scripts/golden/golden-master.json.
/// A refactor must keep every value identical; an intentional change regenerates the file with
/// `python3 -B Scripts/capsule.py golden --update` and shows up as a reviewed diff.
/// </summary>
public static class GoldenMasterChecks
{
    const string GoldenPath = "Scripts/golden/golden-master.json";
    const string ActualPath = "TestResults/golden-actual.json";
    const string UpdateArgument = "-capsuleGoldenUpdate";
    const int CombatTicks = 8000;
    const int MotorTicks = 1200;
    const int AllocationCalls = 200000;
    const int MotorAllocationCalls = 100000;
    const long AllocationNoiseBytes = 64 * 1024;
    const uint MinimumActivations = 25;
    static readonly ulong[] CombatSeeds = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
    static readonly ulong[] MotorSeeds = { 11, 12, 13 };
    static readonly ulong[] VoidSeeds = { 21, 22 };
    static readonly long[] PhaseCoverage = new long[6];

    [Serializable]
    sealed class GoldenFile
    {
        public List<string> keys = new List<string>();
        public List<string> values = new List<string>();
    }

    public static string Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run golden master in Edit Mode.");
        Directory.CreateDirectory("TestResults");
        File.Delete("TestResults/golden-checks.xml");
        // Earlier suites install their own ability catalogues (CombatContract.Install) and do not restore them.
        // The golden must measure the shipped defaults regardless of which suites ran before it in the same batch.
        CombatContract.ResetDefaults();

        var actual = new SortedDictionary<string, string>(StringComparer.Ordinal);
        CollectContracts(actual);
        CollectSchemas(actual);
        Array.Clear(PhaseCoverage, 0, PhaseCoverage.Length);
        foreach (ulong seed in CombatSeeds) actual["combat.fuzz." + seed] = RunCombatFuzz(seed);
        for (int p = 1; p < PhaseCoverage.Length; p++)
        {
            if (PhaseCoverage[p] == 0)
                throw new InvalidOperationException("Golden fuzz never reached cast phase " + (CastPhase)p + "; widen the generator.");
        }
        actual["combat.fuzz.coverage"] = string.Join("/", PhaseCoverage);
        CollectMotor(actual);
        actual["combat.scripted.oversizedBatchWhileChanneling"] = RunOversizedBatchWhileChanneling();
        actual["motor.freshAction"] = CollectFreshAction();
        actual["alloc.combat.begin"] = MeasureCombatAllocation().ToString();
        actual["alloc.combat.movement"] = MeasureMovementAllocation().ToString();
        // Last: the example catalogue is installed here and the reference defaults are restored before returning.
        CollectExamples(actual);

        WriteGolden(ActualPath, actual);
        // Regeneration needs an explicit argument that only `capsule.py golden --update` passes; verify never does.
        bool update = Array.IndexOf(Environment.GetCommandLineArgs(), UpdateArgument) >= 0;
        if (update)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(GoldenPath));
            WriteGolden(GoldenPath, actual);
            WriteJunit(actual.Keys.Select(k => (k, (string)null)).ToList());
            return "golden master regenerated: " + actual.Count + " entries";
        }

        var cases = new List<(string name, string failure)>();
        if (!File.Exists(GoldenPath))
        {
            cases.Add(("golden file exists", GoldenPath + " is missing; run capsule.py golden --update from the unchanged code and commit it."));
        }
        else
        {
            var golden = ReadGolden(GoldenPath);
            foreach (var pair in actual)
            {
                golden.TryGetValue(pair.Key, out string expected);
                cases.Add((pair.Key, Compare(pair.Key, expected, pair.Value)));
            }
            foreach (string removed in golden.Keys.Where(k => !actual.ContainsKey(k)))
            {
                cases.Add((removed, "present in the golden master but no longer produced"));
            }
        }
        WriteJunit(cases);
        var failures = cases.Where(c => c.failure != null).ToList();
        if (failures.Count > 0)
        {
            throw new InvalidOperationException("Golden master changed:\n" + string.Join("\n", failures.Select(f => f.name + ": " + f.failure)));
        }
        return cases.Count + " golden master entries identical";
    }

    // ---- comparison -------------------------------------------------------------------------------------------

    static string Compare(string key, string expected, string actual)
    {
        if (expected == null) return "new entry not in the golden master (actual " + actual + ")";
        if (key.StartsWith("alloc.", StringComparison.Ordinal))
        {
            // Allocation may only go down.
            return long.Parse(actual) <= long.Parse(expected) ? null : "allocated " + actual + " bytes, golden allows " + expected;
        }
        return expected == actual ? null : "expected " + expected + " but got " + actual;
    }

    // ---- contracts and wire schema ---------------------------------------------------------------------------

    static void CollectContracts(IDictionary<string, string> into)
    {
        into["contract.fingerprint"] = ControllerContract.Fingerprint;
        into["contract.combatIdentity"] = CombatContract.Identity;
        into["contract.protocol"] = ControllerContract.Protocol.ToString();
        into["contract.content"] = ControllerContract.Content;
    }

    // Field names and types in declaration order: PurrNet packs IPackedAuto structs in that order.
    static void CollectSchemas(IDictionary<string, string> into)
    {
        foreach (Type type in typeof(ControllerContract).Assembly.GetTypes()
                     .Where(t => t.IsValueType && !t.IsEnum && t.GetInterfaces().Any(i => i.Name.StartsWith("IPackedAuto") || i.Name
                         .StartsWith("IPredictedData")))
                     .OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(f => f.MetadataToken);
            into["schema." + type.FullName] = string.Join(";", fields.Select(f => f.Name + ":" + f.FieldType.Name));
        }
    }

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

    // ---- motor (real CharacterController physics) ------------------------------------------------------------

    static void CollectMotor(IDictionary<string, string> into)
    {
        var authored = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEngine.SceneManagement.Scene fixture = default;
        GameObject go = null;
        try
        {
            fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(fixture);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ControllerContractValidator.PrefabPath);
            go = new GameObject("Golden master motor");
            go.layer = LayerMask.NameToLayer("Player");
            var controller = go.AddComponent<CharacterController>();
            var template = prefab.GetComponent<CharacterController>();
            controller.height = template.height;
            controller.radius = template.radius;
            controller.center = template.center;
            controller.skinWidth = template.skinWidth;
            controller.stepOffset = template.stepOffset;
            controller.slopeLimit = template.slopeLimit;
            controller.minMoveDistance = template.minMoveDistance;
            foreach (ulong seed in MotorSeeds) into["motor.walk." + seed] = RunMotor(controller, go, seed, new Vector3(-15, .04f, -12), MotorTicks);
            // Far outside the arena nothing supports the capsule: it falls past the kill plane and recovers at its spawn.
            foreach (ulong seed in VoidSeeds) into["motor.void." + seed] = RunMotor(controller, go, seed, new Vector3(500, 5, 500), 900);
            into["alloc.motor.step"] = MeasureMotorAllocation(controller, go).ToString();
        }
        finally
        {
            if (go) UnityEngine.Object.DestroyImmediate(go);
            if (fixture.IsValid()) EditorSceneManager.CloseScene(fixture, true);
            if (authored.IsValid()) UnityEngine.SceneManagement.SceneManager.SetActiveScene(authored);
        }
    }

    static string RunMotor(CharacterController controller, GameObject go, ulong seed, Vector3 start, int ticks)
    {
        var rng = new Rng(seed);
        var chain = new Chain();
        controller.enabled = false;
        go.transform.position = start;
        controller.enabled = true;
        Physics.SyncTransforms();
        var state = new CapsuleMotor.MoveState { spawn = start, facing = Vector3.forward };
        uint jumpSequence = 0, dashSequence = 0;
        Vector2 move = Vector2.up;
        bool run = false;
        for (int i = 0; i < ticks; i++)
        {
            if (rng.Chance(8)) move = new Vector2(rng.Range(-1f, 1f), rng.Range(-1f, 1f));
            if (rng.Chance(4)) run = !run;
            if (rng.Chance(3)) jumpSequence++;
            if (rng.Chance(3)) dashSequence++;
            var input = new CapsuleMotor.MoveInput { move = move, run = run, jumpSequence = jumpSequence, dashSequence = dashSequence, hasSample = !rng
                .Chance(5) };
            if (rng.Chance(1)) input.move = new Vector2(float.NaN, 2);
            // Sequence window edges: advance exactly MaxActionAdvance is legal, one more is not.
            if (rng.Chance(2)) input.jumpSequence = unchecked(state.jumpConsumed + (uint)ControllerContract.MaxActionAdvance + (uint)rng.Next(0, 2));
            if (rng.Chance(2)) input.dashSequence = unchecked(state.dashConsumed + (uint)ControllerContract.MaxActionAdvance + (uint)rng.Next(0, 2));
            var constraint = rng.Chance(10) ? new MovementConstraint { enabled = true, speedScale = .5f, blockActions = rng.Chance(30) } : default;
            CapsuleSimulation.Step(controller, input, ref state, 1f / 60, 1, constraint);
            Physics.SyncTransforms();
            chain.Add(state);
            chain.Add(go.transform.position);
            chain.Add(go.transform.rotation);
        }
        Vector3 end = go.transform.position;
        return chain.Hex() + " end=" + end.x.ToString("R", CultureInfo.InvariantCulture) + "," + end.y.ToString("R", CultureInfo.InvariantCulture) + "," +
               end.z.ToString("R", CultureInfo.InvariantCulture) +
               " jumps=" + state.jumpActivations + " dashes=" + state.dashActivations + " recoveries=" + state.recoverySequence;
    }

    // ---- hashing ----------------------------------------------------------------------------------------------

    /// <summary>SHA-256 chain: digest = SHA256(previous digest || canonical bytes of the value).</summary>
    sealed class Chain
    {
        byte[] _digest = new byte[32];

        public void Add(object value)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(_digest);
                Write(writer, value);
                writer.Flush();
                using (var sha = SHA256.Create()) _digest = sha.ComputeHash(stream.ToArray());
            }
        }

        public string Hex() => BitConverter.ToString(_digest).Replace("-", "").ToLowerInvariant();

        static void Write(BinaryWriter w, object v)
        {
            switch (v)
            {
                case null: throw new NotSupportedException("null in golden state");
                case bool b: w.Write(b); return;
                case byte b: w.Write(b); return;
                case sbyte b: w.Write(b); return;
                case short n: w.Write(n); return;
                case ushort n: w.Write(n); return;
                case int n: w.Write(n); return;
                case uint n: w.Write(n); return;
                case long n: w.Write(n); return;
                case ulong n: w.Write(n); return;
                case float f: w.Write(BitConverter.SingleToInt32Bits(f)); return;
                case double d: w.Write(BitConverter.DoubleToInt64Bits(d)); return;
                case string s: w.Write(Encoding.UTF8.GetBytes(s)); return;
            }
            Type type = v.GetType();
            if (type.IsEnum)
            {
                Write(w, Convert.ChangeType(v, Enum.GetUnderlyingType(type)));
                return;
            }
            if (!type.IsValueType) throw new NotSupportedException("reference type in golden state: " + type.FullName);
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(f => f.Name, StringComparer
                .Ordinal))
            {
                w.Write(field.Name);
                Write(w, field.GetValue(v));
            }
        }
    }

    /// <summary>xorshift64*: a fixed algorithm, unlike System.Random whose sequence is an implementation detail.</summary>
    sealed class Rng
    {
        ulong _state;

        public Rng(ulong seed)
        {
            _state = seed * 0x9E3779B97F4A7C15UL + 0xD1B54A32D192ED03UL;
        }

        ulong NextRaw()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 0x2545F4914F6CDD1DUL;
        }

        public int Next(int minInclusive, int maxExclusive) => minInclusive + (int)(NextRaw() % (ulong)(maxExclusive - minInclusive));
        public bool Chance(int percent) => Next(0, 100) < percent;
        public float Range(float min, float max) => min + (float)(NextRaw() >> 11) / (1UL << 53) * (max - min);
    }

    // ---- files ------------------------------------------------------------------------------------------------

    static void WriteGolden(string path, IDictionary<string, string> values)
    {
        var file = new GoldenFile();
        foreach (var pair in values)
        {
            file.keys.Add(pair.Key);
            file.values.Add(pair.Value);
        }
        File.WriteAllText(path, JsonUtility.ToJson(file, true) + "\n", new UTF8Encoding(false));
    }

    static Dictionary<string, string> ReadGolden(string path)
    {
        var file = JsonUtility.FromJson<GoldenFile>(File.ReadAllText(path));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < file.keys.Count; i++) result[file.keys[i]] = file.values[i];
        return result;
    }

    static void WriteJunit(IList<(string name, string failure)> cases)
    {
        using (var xml = XmlWriter.Create("TestResults/golden-checks.xml", new XmlWriterSettings { Indent = true }))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name", "GoldenMaster");
            xml.WriteAttributeString("tests", cases.Count.ToString());
            xml.WriteAttributeString("failures", cases.Count(c => c.failure != null).ToString());
            foreach (var c in cases)
            {
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name", c.name);
                if (c.failure != null) xml.WriteElementString("failure", c.failure);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
    }
}
