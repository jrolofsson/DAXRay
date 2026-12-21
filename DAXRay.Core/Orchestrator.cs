// @decision Share one input budget and coverage policy across CLI modes.
using DAXRay.Core.Analysis;
using DAXRay.Core.Models;
using DAXRay.Core.Parsers;
using DAXRay.Core.Utils;

namespace DAXRay.Core;

public class Orchestrator
{
    private readonly SafeFiles files = new();

    /// <summary>Index path bindings once. An unresolved binding can affect any model.</summary>
    public IEnumerable<ModelAnalysisResult> AnalyzeAll(string rootDir)
    {
        var root = Path.GetFullPath(rootDir);
        var models = files.Directories(root, "*.SemanticModel").Order(StringComparer.Ordinal)
            .ToDictionary(path => path, _ => new List<string>(),
                OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        if (models.Count == 0) throw new InvalidDataException();
        var unresolved = false;
        foreach (var report in files.Directories(root, "*.Report").Order(StringComparer.Ordinal))
        {
            var target = ReportBindingResolver.GetBoundModelPath(report, files);
            if (target != null && models.TryGetValue(Path.TrimEndingDirectorySeparator(target), out var matches))
                matches.Add(report);
            else
                unresolved = true;
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (model, reports) in models)
        {
            var result = Analyze(Path.Combine(model, "definition", "tables"), reports, unresolved);
            result.LogicalId = PlatformParser.GetLogicalId(Path.Combine(model, ".platform"), files);
            result.ModelName = Unique(names, Path.GetFileName(model));
            yield return result;
        }
    }

    /// <summary>Analyze one explicit report and model pair.</summary>
    public ModelAnalysisResult AnalyzeSingle(string tables, string report) =>
        Analyze(tables, new[] { report }, false);

    /// <summary>Avoid collisions even when an existing name already has a suffix.</summary>
    private static string Unique(HashSet<string> seen, string name)
    {
        var value = name;
        for (int i = 2; !seen.Add(value.Normalize()); i++) value = $"{name}-{i}";
        return value;
    }

    /// <summary>Withhold candidates unless all required inputs could be analyzed.</summary>
    private ModelAnalysisResult Analyze(string tables, IReadOnlyList<string> reports, bool unresolved)
    {
        var result = new ModelAnalysisResult();
        if (unresolved) result.Diagnostics.Add("Unresolved report binding.");
        if (reports.Count == 0) result.Diagnostics.Add("No bound reports.");
        result.Measures = new TmdlParser(files).ParseFromDirectory(tables).ToList();
        if (result.Measures.Count == 0) result.Diagnostics.Add("No measures parsed.");

        var parser = new ReportParser(files);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < reports.Count; index++)
        {
            var report = reports[index];
            try
            {
                var usages = parser.ParseFromDirectory(report).ToList();
                if (usages.Count == 0) throw new InvalidDataException();
                foreach (var usage in usages)
                {
                    var name = Unique(names, usage.ReportName);
                    result.Usages.Add(usage with { ReportName = name });
                    result.ReportMeasureMap.Add(name, usage.MeasureRefs.ToHashSet());
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or Newtonsoft.Json.JsonException)
            {
                result.Diagnostics.Add($"Report {index + 1} missing, malformed or unsupported.");
            }
        }

        var analyzer = new Analyzer();
        result.UnknownReferences = analyzer.FindUnknownReferences(result.Measures, result.Usages);
        if (analyzer.CountUsedMeasures(result.Measures, result.Usages) == 0)
            result.Diagnostics.Add("No known direct measure references.");
        if (result.IsComplete)
            result.UnusedMeasures = analyzer.FindUnusedMeasures(result.Measures, result.Usages).ToList();
        result.DuplicateMeasures = analyzer.FindDuplicates(result.Measures).ToList();
        return result;
    }
}
