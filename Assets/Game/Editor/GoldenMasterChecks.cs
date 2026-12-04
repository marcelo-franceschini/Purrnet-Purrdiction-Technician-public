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
/// with Scripts/golden/golden-master.json. CombatWorldGolden has its own file (Scripts/golden/combat-world-golden.json),
/// compared and regenerated in the same run.
/// A refactor must keep every value identical; an intentional change regenerates the file with
/// `python3 -B Scripts/capsule.py golden --update` and shows up as a reviewed diff.
/// </summary>
public static partial class GoldenMasterChecks
{
    const string GoldenPath = "Scripts/golden/golden-master.json";
    const string ActualPath = "TestResults/golden-actual.json";
    const string CombatWorldGoldenPath = "Scripts/golden/combat-world-golden.json";
    const string CombatWorldActualPath = "TestResults/combat-world-golden-actual.json";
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
        // The CombatWorld fights have their own golden file, so the simulation-core golden above does not change with them.
        var combatWorld = CombatWorldGolden.Collect();

        WriteGolden(ActualPath, actual);
        WriteGolden(CombatWorldActualPath, combatWorld);
        // Regeneration needs an explicit argument that only `capsule.py golden --update` passes; verify never does.
        bool update = Array.IndexOf(Environment.GetCommandLineArgs(), UpdateArgument) >= 0;
        if (update)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(GoldenPath));
            WriteGolden(GoldenPath, actual);
            WriteGolden(CombatWorldGoldenPath, combatWorld);
            WriteJunit(actual.Keys.Concat(combatWorld.Keys).Select(k => (k, (string)null)).ToList());
            return "golden master regenerated: " + actual.Count + " entries, CombatWorld " + combatWorld.Count + " entries";
        }

        var cases = new List<(string name, string failure)>();
        AddCases(cases, GoldenPath, "golden file exists", actual);
        AddCases(cases, CombatWorldGoldenPath, "CombatWorld golden file exists", combatWorld);
        WriteJunit(cases);
        var failures = cases.Where(c => c.failure != null).ToList();
        if (failures.Count > 0)
        {
            throw new InvalidOperationException("Golden master changed:\n" + string.Join("\n", failures.Select(f => f.name + ": " + f.failure)));
        }
        return cases.Count + " golden master entries identical";
    }

    // ---- comparison -------------------------------------------------------------------------------------------

    // One case per produced value, plus one per golden entry that is no longer produced.
    static void AddCases(List<(string name, string failure)> cases, string goldenPath, string existsName, IDictionary<string, string> actual)
    {
        if (!File.Exists(goldenPath))
        {
            cases.Add((existsName, goldenPath + " is missing; run capsule.py golden --update from the unchanged code and commit it."));
            return;
        }
        var golden = ReadGolden(goldenPath);
        foreach (var pair in actual)
        {
            golden.TryGetValue(pair.Key, out string expected);
            cases.Add((pair.Key, Compare(pair.Key, expected, pair.Value)));
        }
        foreach (string removed in golden.Keys.Where(k => !actual.ContainsKey(k)))
        {
            cases.Add((removed, "present in " + goldenPath + " but no longer produced"));
        }
    }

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
