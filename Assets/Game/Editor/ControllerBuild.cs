using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CapsuleGame;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ControllerBuild
{
    static void NormalizeBuildSettings()
    {
        // Unity can enable Connect during the first player build. The lab has
        // optional cloud startup disabled; persist that same setting before every
        // digest and after BuildPipeline so all artifact identities stay stable.
        var settings = Type.GetType("UnityEngine.Connect.UnityConnectSettings, UnityEngine.UnityConnectModule", false)
            ?? throw new InvalidOperationException("Unity Connect settings API unavailable.");
        var enabled = settings.GetProperty("enabled", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection
            .BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Unity Connect enabled property unavailable.");
        enabled.SetValue(null, false);
        PlayerSettings.bundleVersion = ControllerContract.Release;
        // SRP serializes a stripped runtime settings list while building a player.
        // Its OnBeforeSerialize clears that derived list outside a build. Persist
        // the Editor representation before hashing and after BuildPipeline returns;
        // the entire asset remains covered by the source-drift guard below.
        if (BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Normalize settings outside player serialization.");
        var renderSettings = AssetDatabase.FindAssets("t:RenderPipelineGlobalSettings", new[] { "Assets" });
        if (renderSettings.Length == 0)
            throw new InvalidOperationException("The project's render-pipeline global settings are required.");
        foreach (var guid in renderSettings)
            EditorUtility.SetDirty(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid)));
        AssetDatabase.SaveAssets();
    }

    [Serializable]
    public sealed class BuildState
    {
        public string status, target, kind, artifact, release, configuration, sourceDigest, unity, utc, error, provenanceScope;
        public bool smokeHooks;
        public bool diagnosticHooks;
        public int schemaVersion = 2;
        public string runId, sourceCommit;
        public BuildFile[] files = Array.Empty<BuildFile>();
    }

    [Serializable]
    public sealed class BuildFile
    {
        public string path, sha256;
        public long bytes;
    }

    static readonly string BuildRunId = Environment.GetEnvironmentVariable("CAPSULE_BUILD_RUN_ID") ?? Guid.NewGuid().ToString("N");
    public static string StatusFile => Path.GetFullPath("TestResults/build-status.json");

    static bool IncludeSourceFile(string path)
    {
        var normalized = path.Replace('\\', '/');
        if (normalized.Contains("/__pycache__/", StringComparison.Ordinal) ||
            normalized.EndsWith(".pyc", StringComparison.OrdinalIgnoreCase) ||
            normalized.EndsWith(".pyo", StringComparison.OrdinalIgnoreCase))
            return false;
        var name = Path.GetFileName(normalized);
        return !string.Equals(name, ".DS_Store", StringComparison.Ordinal) &&
               !string.Equals(name, "Thumbs.db", StringComparison.OrdinalIgnoreCase);
    }

    static string[] SourceFiles() => Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
        .Concat(Directory.GetFiles("Scripts", "*", SearchOption.AllDirectories))
        .Concat(Directory.GetFiles("ProjectSettings", "*", SearchOption.AllDirectories))
        .Concat(new[] { "Packages/manifest.json", "Packages/packages-lock.json" })
        .Concat(Directory.GetFiles("Packages/dev.purrnet.purrdiction", "*", SearchOption.AllDirectories))
        .Where(IncludeSourceFile)
        .OrderBy(p => p.Replace('\\', '/'), StringComparer.Ordinal).ToArray();

    static string[] SourceFileHashes() => SourceFiles().Select(path =>
    {
        using var hash = SHA256.Create();
        return path.Replace('\\', '/') + "\t" + BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
    }).ToArray();

    static void Preflight(string kind, bool smoke, bool linux)
    {
        if (kind != "client" && kind != "server")
            throw new ArgumentException("Build kind must be client or server.");
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty || UnityEditor.SceneManagement.PrefabStageUtility
            .GetCurrentPrefabStage() != null)
            throw new InvalidOperationException("Stop play, close prefab editing, and save the lab before building.");
        ControllerContractValidator.ValidateLab();
        CombatContractValidator.ValidateLab();
        if (PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Contains("CAPSULE_SMOKE_TESTS") ||
            PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Server).Contains("CAPSULE_SMOKE_TESTS") ||
            PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Contains("CAPSULE_COMBAT_DIAGNOSTICS") ||
            PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Server).Contains("CAPSULE_COMBAT_DIAGNOSTICS"))
            throw new InvalidOperationException("Smoke/diagnostic hooks belong only in per-build extra defines.");
        if (kind == "server")
        {
            var variation = linux
                ? (smoke ? "PlaybackEngines/LinuxStandaloneSupport/Variations/linux64_server_development_mono" :
                    "PlaybackEngines/LinuxStandaloneSupport/Variations/linux64_server_nondevelopment_mono")
                : (smoke ? "PlaybackEngines/WindowsStandaloneSupport/Variations/win64_server_development_mono" :
                    "PlaybackEngines/WindowsStandaloneSupport/Variations/win64_server_nondevelopment_mono");
            if (!Directory.Exists(Path.Combine(EditorApplication.applicationContentsPath, variation)))
                throw new InvalidOperationException($"Install {(linux ? "Linux" : "Windows")} Dedicated Server Build Support ({variation}) for this Editor.");
        }
        else if (linux && !Directory.Exists(Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/LinuxStandaloneSupport")))
        {
            throw new InvalidOperationException("Install Linux Build Support (Mono) for this Editor.");
        }
    }

    public static string SourceDigest()
    {
        using var sha = SHA256.Create();
        var paths = SourceFiles();
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, true))
        {
            writer.Write("all-assets+scripts+project-settings+embedded-sdk-v4");
            foreach (var path in paths)
            {
                writer.Write(path.Replace('\\', '/'));
                var content = File.ReadAllBytes(path);
                writer.Write(content.Length);
                writer.Write(content);
            }
        }
        return BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-", "").ToLowerInvariant();
    }

    static string ExecutableName(bool linux) => linux ? "CapsuleLab.x86_64" : "CapsuleLab.exe";

    public static string Build(string kind, bool smoke) => Build(kind, smoke, false);

    public static string Build(string kind, bool smoke, bool linux, bool owner = false, bool capacity = false)
    {
        if ((owner && (smoke || !linux)) || (capacity && (!smoke || !linux)))
            throw new ArgumentException("Owner builds are non-smoke Linux builds; capacity builds are Linux smoke builds.");
        Preflight(kind, smoke, linux);
        // Normalize both explicit backends before hashing: the first server build must not
        // change ProjectSettings after the client manifest has captured its provenance.
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Server, ScriptingImplementation.Mono2x);
        NormalizeBuildSettings();
        var variant = capacity ? "capacity" : owner ? "owner" : smoke ? "smoke" : "release";
        var relativeRoot = linux
            ? $"Build/Linux/V{ControllerContract.Release}/{variant}/{kind}"
            : $"Build/V{ControllerContract.Release}/{variant}/{kind}";
        var directory = Path.GetFullPath(relativeRoot);
        Directory.CreateDirectory(directory);
        var executable = ExecutableName(linux);
        var state = new BuildState
        {
            status = "building",
            target = linux ? "linux" : "windows",
            kind = kind,
            release = ControllerContract.Release,
            configuration = ControllerContract.Fingerprint,
            sourceDigest = SourceDigest(),
            unity = Application.unityVersion,
            utc = DateTime.UtcNow.ToString("O"),
            smokeHooks = smoke,
            diagnosticHooks = smoke || owner,
            provenanceScope = "all-assets+scripts+project-settings+embedded-sdk-v4",
            artifact = Path.Combine(directory, executable)
        };
        state.runId = BuildRunId;
        state.sourceCommit = SourceCommit();
        // Invalidate an older successful artifact before invoking any build work.
        WriteArtifactState(state, directory);
        var stagingRoot = linux
            ? $"Build/Linux/V{ControllerContract.Release}/.staging/{Guid.NewGuid():N}/{kind}"
            : $"Build/V{ControllerContract.Release}/.staging/{Guid.NewGuid():N}/{kind}";
        var staging = Path.GetFullPath(stagingRoot);
        RequireBuildPath(staging);
        Directory.CreateDirectory(staging);
        var sourceFilesBefore = SourceFileHashes();
        var originalSubtarget = EditorUserBuildSettings.standaloneBuildSubtarget;
        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ControllerSceneBuilder.ScenePath },
                target = linux ? BuildTarget.StandaloneLinux64 : BuildTarget.StandaloneWindows64,
                subtarget = (int)(kind == "server" ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
                locationPathName = Path.Combine(staging, executable),
                options = smoke ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = capacity ? new[] { "CAPSULE_SMOKE_TESTS", "CAPSULE_COMBAT_DIAGNOSTICS", "LAB_CAPACITY_100" } : smoke ?
                    new[] { "CAPSULE_SMOKE_TESTS", "CAPSULE_COMBAT_DIAGNOSTICS" } : owner ? new[] { "CAPSULE_COMBAT_DIAGNOSTICS" } : Array.Empty<string>()
            });
        }
        catch (Exception e)
        {
            state.status = "failed";
            state.error = e.ToString();
            WriteArtifactState(state, directory);
            throw;
        }
        finally
        {
            EditorUserBuildSettings.standaloneBuildSubtarget = originalSubtarget;
            try
            {
                NormalizeBuildSettings();
            }
            catch (Exception error)
            {
                state.status = "failed";
                state.error = error.ToString();
                WriteArtifactState(state, directory);
                throw;
            }
        }
        if (SourceDigest() != state.sourceDigest)
        {
            var sourceFilesAfter = SourceFileHashes();
            File.WriteAllLines("TestResults/source-before-build.tsv", sourceFilesBefore);
            File.WriteAllLines("TestResults/source-after-build.tsv", sourceFilesAfter);
            var changed = sourceFilesBefore.Except(sourceFilesAfter).Select(p => "BEFORE " + p)
                .Concat(sourceFilesAfter.Except(sourceFilesBefore).Select(p => "AFTER " + p)).ToArray();
            File.WriteAllLines("TestResults/source-build-drift.txt", changed);
            state.status = "failed";
            state.error = "Build changed qualified source/settings: " + string.Join("; ", changed) + "; rebuild from a stable workspace.";
            WriteArtifactState(state, directory);
            throw new InvalidOperationException(state.error);
        }
        state.status = report.summary.result == BuildResult.Succeeded ? "completed" : "failed";
        state.error = report.summary.result == BuildResult.Succeeded ? null : $"{report.summary.result}: {report.summary.totalErrors} errors";
        if (state.status != "completed")
        {
            WriteArtifactState(state, directory);
            throw new InvalidOperationException(state.error);
        }
        try
        {
            state.files = Directory.GetFiles(staging, "*", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path =>
                {
                    using var hash = SHA256.Create();
                    using var stream = File.OpenRead(path);
                    return new BuildFile
                    {
                        path = path.Substring(staging.Length + 1).Replace('\\', '/'),
                        bytes = stream.Length,
                        sha256 = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant()
                    };
                }).ToArray();
            WriteArtifactState(state, staging);
            RequireBuildPath(directory);
            var previous = directory + ".previous-" + Guid.NewGuid().ToString("N");
            RequireBuildPath(previous);
            // A directory handle can survive both a build and a prior inspection.
            // Keep the destination directory in place; its manifest is already
            // invalid, so no runner may use a partially published tree.
            var inventory = new HashSet<string>(state.files.Select(file => file.path), StringComparer.OrdinalIgnoreCase);
            Directory.CreateDirectory(directory);
            foreach (var oldFile in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            {
                var relative = oldFile.Substring(directory.Length + 1).Replace('\\', '/');
                if (relative == "build-manifest.json" || inventory.Contains(relative))
                    continue;
                var retained = Path.Combine(previous, relative);
                RequireBuildPath(retained);
                Directory.CreateDirectory(Path.GetDirectoryName(retained));
                File.Move(oldFile, retained);
            }
            foreach (var file in state.files)
            {
                var target = Path.Combine(directory, file.path);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(Path.Combine(staging, file.path), target, true);
                if (linux && string.Equals(file.path, executable, StringComparison.Ordinal) &&
                    Application.platform == RuntimePlatform.LinuxEditor)
                {
                    EnsureExecutableBit(target);
                }
                using var hash = SHA256.Create();
                using var copied = File.OpenRead(target);
                var digest = BitConverter.ToString(hash.ComputeHash(copied)).Replace("-", "").ToLowerInvariant();
                if (copied.Length != file.bytes || digest != file.sha256)
                    throw new InvalidOperationException("Published player file differs from staging: " + file.path);
            }
            if (Directory.GetFiles(directory, "*", SearchOption.AllDirectories).Length != state.files.Length + 1)
                throw new InvalidOperationException("Published player inventory contains unexpected files.");
            WriteArtifactState(state, directory);
        }
        catch (Exception error)
        {
            state.status = "failed";
            state.error = error.ToString();
            Directory.CreateDirectory(directory);
            WriteArtifactState(state, directory);
            throw;
        }
        return state.artifact;
    }

    static void EnsureExecutableBit(string path)
    {
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "/bin/chmod",
            Arguments = "+x \"" + path.Replace("\"", "\\\"") + "\"",
            UseShellExecute = false,
            CreateNoWindow = true
        });
        process?.WaitForExit();
    }

    static void RequireBuildPath(string path)
    {
        var root = Path.GetFullPath("Build") + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Build publication must stay inside the project Build directory.");
    }

    static void WriteArtifactState(BuildState state, string directory)
    {
        Write(state);
        var target = Path.Combine(directory, "build-manifest.json");
        var temporary = target + ".tmp";
        File.WriteAllText(temporary, JsonUtility.ToJson(state, true));
        if (File.Exists(target))
            File.Replace(temporary, target, null);
        else
            File.Move(temporary, target);
    }

    static string SourceCommit()
    {
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "git",
            Arguments = "rev-parse HEAD",
            WorkingDirectory = Path.GetFullPath("."),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        });
        var revision = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        if (process.ExitCode != 0 || revision.Length != 40)
            throw new InvalidOperationException("Git source revision unavailable.");
        return revision;
    }

    static void Write(BuildState state)
    {
        Directory.CreateDirectory("TestResults");
        File.WriteAllText(StatusFile, JsonUtility.ToJson(state, true));
    }

    public static void RunChecksBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Use a separate batch workspace.");
        NormalizeBuildSettings();
        EditorSceneManager.OpenScene(ControllerSceneBuilder.ScenePath);
        CapsuleMotorChecks.Run();
        CombatChecks.Run();
        TrainingChecks.Run();
        ShieldChecks.Run();
        ModifierChecks.Run();
        AuthorityChecks.Run();
        InputTimingChecks.Run();
        InputClockSdkChecks.Run();
        ToolingChecks.Run();
        AbilityExampleChecks.Run();
        AbilityNextChecks.Run();
        SessionNetworkChecks.Run();
        GoldenMasterChecks.Run();
    }

    /// <summary>Only the golden master: the fast loop while refactoring (capsule.py golden).</summary>
    public static void RunGoldenBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Use a separate batch workspace.");
        NormalizeBuildSettings();
        EditorSceneManager.OpenScene(ControllerSceneBuilder.ScenePath);
        GoldenMasterChecks.Run();
    }

    static void EnsureBatchScene()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Use a separate batch workspace.");
        NormalizeBuildSettings();
        EditorSceneManager.OpenScene(ControllerSceneBuilder.ScenePath);
    }

    public static void RunBatch()
    {
        RunChecksBatch();
        Build("client", true, false);
        Build("server", true, false);
        Build("client", false, false);
        Build("server", false, false);
    }

    public static void RunLinuxBatch()
    {
        RunChecksBatch();
        Build("client", true, true);
        Build("server", true, true);
        Build("client", false, true);
        Build("server", false, true);
    }

    public static void BuildLinuxSmokeBatch()
    {
        EnsureBatchScene();
        Build("client", true, true);
        Build("server", true, true);
    }

    public static void BuildLinuxReleaseBatch()
    {
        EnsureBatchScene();
        Build("client", false, true);
        Build("server", false, true);
    }

    public static void BuildWindowsClientSmokeBatch()
    {
        EnsureBatchScene();
        Build("client", true, false);
    }
    public static void BuildWindowsServerSmokeBatch()
    {
        EnsureBatchScene();
        Build("server", true, false);
    }
    public static void BuildWindowsClientReleaseBatch()
    {
        EnsureBatchScene();
        Build("client", false, false);
    }
    public static void BuildWindowsServerReleaseBatch()
    {
        EnsureBatchScene();
        Build("server", false, false);
    }
    public static void BuildLinuxClientSmokeBatch()
    {
        EnsureBatchScene();
        Build("client", true, true);
    }
    public static void BuildLinuxServerSmokeBatch()
    {
        EnsureBatchScene();
        Build("server", true, true);
    }
    public static void BuildLinuxClientReleaseBatch()
    {
        EnsureBatchScene();
        Build("client", false, true);
    }
    public static void BuildLinuxServerReleaseBatch()
    {
        EnsureBatchScene();
        Build("server", false, true);
    }

    // Owner Linux launcher (December 1, 2026): Build/Linux/V<release>/owner, run by Scripts/Linux/launch.sh.
    // Linux64 target, combat diagnostics (volumes, collision sources, freeze) without the smoke-test hooks.
    public static void BuildLinuxOwnerBatch()
    {
        EnsureBatchScene();
        Build("client", false, true, owner: true);
        Build("server", false, true, owner: true);
    }

    // Side task (December 1, 2026): LAB_CAPACITY_100 smoke variant (100 players, server bots).
    public static void BuildLinuxCapacityBatch()
    {
        EnsureBatchScene();
        Build("client", true, true, capacity: true);
        Build("server", true, true, capacity: true);
    }

    public static void BuildFromEnvBatch()
    {
        EnsureBatchScene();
        var target = (Environment.GetEnvironmentVariable("CAPSULE_BUILD_TARGET") ?? "windows").Trim().ToLowerInvariant();
        var kind = (Environment.GetEnvironmentVariable("CAPSULE_BUILD_KIND") ?? "client").Trim().ToLowerInvariant();
        var variant = (Environment.GetEnvironmentVariable("CAPSULE_BUILD_VARIANT") ?? "release").Trim().ToLowerInvariant();
        if (target != "windows" && target != "linux")
            throw new ArgumentException("CAPSULE_BUILD_TARGET must be windows or linux.");
        if (variant != "smoke" && variant != "release")
            throw new ArgumentException("CAPSULE_BUILD_VARIANT must be smoke or release.");
        Build(kind, variant == "smoke", target == "linux");
    }
}
