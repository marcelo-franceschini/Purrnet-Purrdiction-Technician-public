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

public static partial class ControllerBuild
{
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
