using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Stopwatch = System.Diagnostics.Stopwatch;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Measures Linux builds under each scripting backend and managed stripping level named in the CAPSULE_BACKEND_MEASURE
/// variable. An entry is [role/]backend[:stripping]: the role is client (default) or server, the backend is mono or il2cpp,
/// and the stripping level is a ManagedStrippingLevel name or "current". The builds use the release settings of
/// ControllerBuild: the ControllerLab scene, no extra defines, BuildOptions.None and the player or server subtarget.
/// Output goes to TestResults/backend-measure/&lt;stamp&gt;/summary.txt. Nothing is applied to the project: the backend,
/// stripping level and subtarget are restored in a finally block, and the restored values are printed beside the originals.
/// Run with: Unity -batchmode -quit -projectPath . -executeMethod BackendMeasurement.RunBatch
/// </summary>
public static class BackendMeasurement
{
    const string OutputDirectory = "TestResults/backend-measure";
    const string VariableName = "CAPSULE_BACKEND_MEASURE";
    const string DefaultPlan = "mono:current,il2cpp:current,server/mono:current,server/il2cpp:current";

    public static void RunBatch()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run BackendMeasurement.RunBatch in batch mode.");
        var configured = Environment.GetEnvironmentVariable(VariableName);
        var steps = Parse(string.IsNullOrWhiteSpace(configured) ? DefaultPlan : configured);
        var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        var directory = Path.GetFullPath(Path.Combine(OutputDirectory, stamp));
        if (Directory.Exists(directory)) throw new InvalidOperationException("Output already exists: " + directory);
        Directory.CreateDirectory(directory);
        EditorSceneManager.OpenScene(ControllerSceneBuilder.ScenePath);
        var original = Capture();
        var lines = new StringBuilder();
        lines.AppendLine("original: " + Describe(original));
        try
        {
            foreach (var step in steps)
            {
                lines.AppendLine(Measure(directory, step));
            }
        }
        finally
        {
            Apply(original);
            AssetDatabase.SaveAssets();
        }
        var restored = Capture();
        lines.AppendLine("restored: " + Describe(restored) + " | matches original: " + (Describe(restored) == Describe(original)));
        File.WriteAllText(Path.Combine(directory, "summary.txt"), lines.ToString(), Encoding.UTF8);
        Debug.Log(lines.ToString());
    }

    static string Measure(string directory, Step step)
    {
        var named = step.Server ? NamedBuildTarget.Server : NamedBuildTarget.Standalone;
        var subtarget = step.Server ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player;
        PlayerSettings.SetScriptingBackend(named, step.Backend);
        if (step.Stripping.HasValue) PlayerSettings.SetManagedStrippingLevel(named, step.Stripping.Value);
        EditorUserBuildSettings.standaloneBuildSubtarget = subtarget;
        var stripping = PlayerSettings.GetManagedStrippingLevel(named);
        var role = step.Server ? "server" : "client";
        var output = Path.Combine(directory, role + "-" + step.Backend + "-" + stripping);
        Directory.CreateDirectory(output);
        var watch = Stopwatch.StartNew();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ControllerSceneBuilder.ScenePath },
            target = BuildTarget.StandaloneLinux64,
            subtarget = (int)subtarget,
            locationPathName = Path.Combine(output, "CapsuleLab.x86_64"),
            options = BuildOptions.None,
        });
        watch.Stop();
        var summary = report.summary;
        var files = Directory.GetFiles(output, "*", SearchOption.AllDirectories);
        var bytes = files.Sum(file => new FileInfo(file).Length);
        return role + " " + step.Backend + " stripping=" + stripping + ": result=" + summary.result + " errors=" + summary.totalErrors +
               " wallSeconds=" + watch.Elapsed.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture) +
               " reportTime=" + summary.totalTime + " reportSize=" + summary.totalSize + " outputBytes=" + bytes + " files=" + files.Length;
    }

    static Settings Capture()
    {
        return new Settings
        {
            ClientBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone),
            ClientStripping = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Standalone),
            ServerBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Server),
            ServerStripping = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Server),
            Subtarget = EditorUserBuildSettings.standaloneBuildSubtarget,
        };
    }

    static void Apply(Settings settings)
    {
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, settings.ClientBackend);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, settings.ClientStripping);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Server, settings.ServerBackend);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Server, settings.ServerStripping);
        EditorUserBuildSettings.standaloneBuildSubtarget = settings.Subtarget;
    }

    static string Describe(Settings settings)
    {
        return "client backend=" + settings.ClientBackend + " stripping=" + settings.ClientStripping +
               " | server backend=" + settings.ServerBackend + " stripping=" + settings.ServerStripping +
               " | subtarget=" + settings.Subtarget;
    }

    static Step[] Parse(string plan)
    {
        return plan.Split(',').Select(entry => ParseStep(entry.Trim())).ToArray();
    }

    static Step ParseStep(string entry)
    {
        var parts = entry.Split(':');
        var target = parts[0].Trim();
        var slash = target.IndexOf('/');
        var role = slash < 0 ? "client" : target.Substring(0, slash);
        var backend = slash < 0 ? target : target.Substring(slash + 1);
        if (role != "client" && role != "server") throw new ArgumentException("Unknown role: " + role);
        var hasStripping = parts.Length > 1 && parts[1].Trim() != "current";
        return new Step
        {
            Server = role == "server",
            Backend = ParseBackend(backend),
            Stripping = hasStripping ? ParseStripping(parts[1]) : (ManagedStrippingLevel?)null,
        };
    }

    static ScriptingImplementation ParseBackend(string name)
    {
        switch (name.Trim().ToLowerInvariant())
        {
            case "mono": return ScriptingImplementation.Mono2x;
            case "il2cpp": return ScriptingImplementation.IL2CPP;
            default: throw new ArgumentException("Unknown scripting backend: " + name);
        }
    }

    static ManagedStrippingLevel ParseStripping(string name)
    {
        return (ManagedStrippingLevel)Enum.Parse(typeof(ManagedStrippingLevel), name.Trim(), true);
    }

    sealed class Step
    {
        public bool Server;
        public ScriptingImplementation Backend;
        public ManagedStrippingLevel? Stripping;
    }

    sealed class Settings
    {
        public ScriptingImplementation ClientBackend;
        public ManagedStrippingLevel ClientStripping;
        public ScriptingImplementation ServerBackend;
        public ManagedStrippingLevel ServerStripping;
        public StandaloneBuildSubtarget Subtarget;
    }
}
