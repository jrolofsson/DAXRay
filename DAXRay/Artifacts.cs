// @decision Redact before serialization, including duplicate group members.
using DAXRay.Core;
using DAXRay.Core.Models;
using DAXRay.Core.Reporting;
using DAXRay.Core.Utils;
using System.Text.Json;

internal static class Artifacts
{
    /// <summary>Write a fresh artifact set with a consolidated summary.</summary>
    public static void Write(List<ModelAnalysisResult> results, string output, bool redact)
    {
        Directory.CreateDirectory(output);
        var markdown = new MarkdownReporter();
        using var summary = new StreamWriter(NewFile(output, "summary.md"));
        summary.WriteLine("# DAXRay direct report usage");
        summary.WriteLine("Candidates require manual review of indirect usage and other reports.");
        foreach (var model in results)
        {
            var dir = Path.Combine(output, model.ModelName);
            SafeFiles.EnsureNoLinks(dir);
            Directory.CreateDirectory(dir);
            if (model.ModelName.Length > 0) summary.WriteLine($"## Model {MarkdownReporter.Escape(model.ModelName)}");
            if (redact)
            {
                model.Measures = model.Measures.Select(Redacted).ToList();
                foreach (var group in model.DuplicateMeasures)
                {
                    group.Expression = "";
                    group.Measures = group.Measures.Select(Redacted).ToList();
                }
            }

            WriteJson(dir, "all_measures.json", model.Measures);
            WriteJson(dir, "measures_by_report.json", model.Usages);
            WriteJson(dir, "unused_measures.json", model.UnusedMeasures);
            WriteJson(dir, "duplicates.json", model.DuplicateMeasures);
            WriteJson(dir, "unknown_references.json", model.UnknownReferences);
            WriteJson(dir, "coverage.json", new { model.LogicalId, model.IsComplete, model.Diagnostics, Scope = "Direct visual references" });
            if (!model.IsComplete)
            {
                summary.WriteLine("**Incomplete analysis. Candidates withheld.**");
                foreach (var diagnostic in model.Diagnostics) summary.WriteLine($"- {diagnostic}");
            }
            summary.Write(markdown.RenderSummary(model.Measures, model.Usages, model.UnusedMeasures,
                model.DuplicateMeasures, model.UnknownReferences, model.ReportMeasureMap));
        }
    }

    /// <summary>Retain identifiers only.</summary>
    private static MeasureDefinition Redacted(MeasureDefinition m) => new() { Table = m.Table, Name = m.Name };

    /// <summary>Exclusive creation also rejects preexisting links and file aliases.</summary>
    private static Stream NewFile(string dir, string name) =>
        new FileStream(Path.Combine(dir, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);

    /// <summary>Serialize directly to avoid retaining an extra copy of each artifact.</summary>
    private static void WriteJson<T>(string dir, string name, T data)
    {
        using var file = NewFile(dir, name);
        JsonSerializer.Serialize(file, data, new JsonSerializerOptions { WriteIndented = true });
    }
}
