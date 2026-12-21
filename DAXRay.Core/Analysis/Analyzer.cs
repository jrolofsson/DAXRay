namespace DAXRay.Core.Analysis;

using DAXRay.Core.Models;
using DAXRay.Core.Utils;

// @decision A bracket reference anywhere suppresses a candidate, even without a resolved dependency graph.
public class Analyzer
{
    public IEnumerable<string> FindUnusedMeasures(
        IEnumerable<MeasureDefinition> measures,
        IEnumerable<ReportMeasureUsage> reportUsages)
    {
        var allMeasures = measures
            .Select(m => NameNormalizer.Normalize($"{m.Table}.{m.Name}"))
            .ToHashSet();

        var normalizedUsed = reportUsages
            .SelectMany(r => r.MeasureRefs)
            .Select(NameNormalizer.Normalize)
            .Where(allMeasures.Contains)   // ✅ keep only true measures
            .ToHashSet();

        var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var measure in measures)
        {
            var expression = measure.Expression;
            for (var i = 0; i < expression.Length; i++)
            {
                if (expression[i] != '[') continue;
                var start = ++i;
                while (i < expression.Length)
                {
                    // A stray opening bracket in a string or comment must not mask a later identifier.
                    if (expression[i] == '[') start = i + 1;
                    if (expression[i] == ']')
                    {
                        if (i + 1 == expression.Length || expression[i + 1] != ']') break;
                        i++;
                    }
                    i++;
                }
                referenced.Add(expression[start..i].Replace("]]", "]"));
            }
        }

        return measures
            .Where(m => !referenced.Contains(m.Name))
            .Where(m => !normalizedUsed.Contains(NameNormalizer.Normalize($"{m.Table}.{m.Name}")))
            .Select(m => $"{m.Table}.{m.Name}");
    }

    public IEnumerable<DuplicateMeasureGroup> FindDuplicates(IEnumerable<MeasureDefinition> measures)
    {
        return measures
            .GroupBy(m => m.Table)
            .SelectMany(g =>
                g.GroupBy(m => m.Expression.Trim())
                 .Where(gg => gg.Count() > 1)
                 .Select(gg => new DuplicateMeasureGroup
                 {
                     Table = g.Key,
                     Expression = gg.Key,
                     Measures = gg.ToList()
                 }));
    }

    public int CountUsedMeasures(
        IEnumerable<MeasureDefinition> measures,
        IEnumerable<ReportMeasureUsage> reportUsages)
    {
        var allMeasures = measures
            .Select(m => NameNormalizer.Normalize($"{m.Table}.{m.Name}"))
            .ToHashSet();

        return reportUsages
            .SelectMany(r => r.MeasureRefs)
            .Select(NameNormalizer.Normalize)
            .Where(allMeasures.Contains)   // ✅ only real measures
            .Distinct()
            .Count();
    }

    public UnknownReferencesResult FindUnknownReferences(
        IEnumerable<MeasureDefinition> measures,
        IEnumerable<ReportMeasureUsage> reportUsages)
    {
        var allMeasures = measures
            .Select(m => NameNormalizer.Normalize($"{m.Table}.{m.Name}"))
            .ToHashSet();

        var unknowns = reportUsages
            .SelectMany(r => r.MeasureRefs)
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Where(r => !allMeasures.Contains(NameNormalizer.Normalize(r)))
            .Distinct();

        var result = new UnknownReferencesResult();

        // Report parsers collect only explicit Measure nodes.
        result.BrokenMeasures.AddRange(unknowns.Distinct(StringComparer.OrdinalIgnoreCase));
        return result;
    }
}
