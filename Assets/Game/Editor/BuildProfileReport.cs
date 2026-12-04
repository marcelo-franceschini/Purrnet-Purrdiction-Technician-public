using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

/// <summary>
/// Read-only feasibility report for Unity 6 Build Profiles: the active profile, the profiles in the project, the platform
/// modules installed in this editor, and the classic Build Settings the release build uses today. It writes
/// TestResults/build-profiles/summary.txt and changes no profile, scene or PlayerSettings.
/// Run with: Unity -batchmode -quit -projectPath . -executeMethod BuildProfileReport.RunBatch
/// </summary>
public static class BuildProfileReport
{
    const string OutputDirectory = "TestResults/build-profiles";

    public static void RunBatch()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run BuildProfileReport.RunBatch in batch mode.");
        var directory = Path.GetFullPath(OutputDirectory);
        Directory.CreateDirectory(directory);
        var summary = Summarize();
        File.WriteAllText(Path.Combine(directory, "summary.txt"), summary, Encoding.UTF8);
        Debug.Log(summary);
    }

    static string Summarize()
    {
        var builder = new StringBuilder();
        var active = BuildProfile.GetActiveBuildProfile();
        var profiles = BuildProfile.GetAllBuildProfiles().ToList();
        builder.AppendLine("active build profile: " + (active != null ? active.name : "none (classic Build Settings)"));
        builder.AppendLine("build profiles in project: " + profiles.Count);
        foreach (var profile in profiles)
        {
            builder.AppendLine("  " + profile.name + ": scenes=" + profile.scenes.Count() +
                               ", overrideGlobalScenes=" + profile.overrideGlobalScenes +
                               ", scriptingDefines=[" + string.Join(";", profile.scriptingDefines) + "]");
        }
        var modules = BuildProfile.GetInstalledPlatformModules().ToList();
        builder.AppendLine("installed platform modules: " + modules.Count + " (" +
                           string.Join(", ", modules.Select(module => module.displayName + " " + module.platformGuid)) + ")");
        builder.AppendLine("classic Build Settings: target=" + EditorUserBuildSettings.activeBuildTarget +
                           ", group=" + EditorUserBuildSettings.selectedBuildTargetGroup);
        builder.AppendLine("global scenes in Build Settings: " + EditorBuildSettings.scenes.Length);
        builder.AppendLine("profile-aware build API: " + typeof(BuildPlayerWithProfileOptions).FullName);
        return builder.ToString();
    }
}
