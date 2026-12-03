using System;
using System.IO;
using System.Linq;
using System.Text;
using Unity.ProjectAuditor.Editor;
using UnityEngine;

/// <summary>
/// Runs the Project Auditor module that ships with the Unity 6000.6 editor over the project and writes report.json and
/// summary.txt under TestResults/project-auditor. The output is a diagnostic record: it is never committed.
/// Run with: Unity -batchmode -quit -projectPath . -executeMethod ProjectAuditorReport.RunBatch
/// </summary>
public static class ProjectAuditorReport
{
    const string OutputDirectory = "TestResults/project-auditor";
    const int TopDescriptors = 40;
    const int DescriptionLength = 140;

    public static void RunBatch()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run ProjectAuditorReport.RunBatch in batch mode.");
        var directory = Path.GetFullPath(OutputDirectory);
        Directory.CreateDirectory(directory);
        var report = new ProjectAuditor().Audit(new AnalysisParams(true), null);
        if (!report.IsValid()) throw new InvalidOperationException("Project Auditor returned an invalid report.");
        report.Save(Path.Combine(directory, "report.json"));
        var summary = Summarize(report);
        File.WriteAllText(Path.Combine(directory, "summary.txt"), summary, Encoding.UTF8);
        Debug.Log(summary);
    }

    static string Summarize(Report report)
    {
        var items = report.GetAllIssues().ToList();
        var builder = new StringBuilder();
        builder.AppendLine("Project Auditor summary");
        builder.AppendLine("NumTotalIssues: " + report.NumTotalIssues + " | GetAllIssues: " + items.Count);
        builder.AppendLine("By severity:");
        foreach (var group in items.GroupBy(item => item.Severity).OrderBy(group => group.Key))
        {
            builder.AppendLine("  " + group.Key + ": " + group.Count());
        }
        builder.AppendLine("By category:");
        foreach (var group in items.GroupBy(item => item.Category).OrderByDescending(group => group.Count()))
        {
            builder.AppendLine("  " + group.Key + ": " + group.Count());
        }
        builder.AppendLine("Top descriptors (count, severity, id, first description):");
        foreach (var group in items.GroupBy(item => item.Id.ToString()).OrderByDescending(group => group.Count()).Take(TopDescriptors))
        {
            var first = group.First();
            builder.AppendLine("  " + group.Count() + " " + first.Severity + " " + group.Key + " " + Shorten(first.Description));
        }
        return builder.ToString();
    }

    static string Shorten(string text)
    {
        var line = (text ?? string.Empty).Replace('\n', ' ').Trim();
        return line.Length <= DescriptionLength ? line : line.Substring(0, DescriptionLength) + "...";
    }
}
