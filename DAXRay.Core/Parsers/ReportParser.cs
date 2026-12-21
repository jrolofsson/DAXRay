// Discover explicit measure nodes in legacy report layouts and PBIR visuals.
using DAXRay.Core.Models;
using DAXRay.Core.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DAXRay.Core.Parsers;

public interface IReportParser
{
    IEnumerable<ReportMeasureUsage> ParseFromDirectory(string directoryPath);
}

/// <summary>Extract direct visual references for one report.</summary>
/// <remarks>@decision Fail the report as a unit if its references cannot be resolved.</remarks>
public class ReportParser(SafeFiles? files = null) : IReportParser
{
    private readonly SafeFiles input = files ?? new();

    /// <summary>Read one supported layout without silently accepting absent evidence.</summary>
    public IEnumerable<ReportMeasureUsage> ParseFromDirectory(string reportDir)
    {
        try
        {
            var name = new DirectoryInfo(reportDir).Name;
            var platform = Path.Combine(reportDir, ".platform");
            if (File.Exists(platform))
                name = Text(Parse(input.ReadAllText(platform)).SelectToken("metadata.displayName")) ?? name;
            var refs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var legacy = Path.Combine(reportDir, "report.json");
            var pages = Path.Combine(reportDir, "definition", "pages");
            if (File.Exists(legacy) && !Directory.Exists(pages))
                ReadLegacy(Parse(input.ReadAllText(legacy)), refs);
            else if (!File.Exists(legacy) && Directory.Exists(pages))
            {
                var count = 0;
                foreach (var path in input.Files(pages, "visual.json"))
                {
                    var root = Parse(input.ReadAllText(path));
                    if (root["visual"] is not JObject && root["visualGroup"] is not JObject)
                        throw new InvalidDataException();
                    if (root["visual"] is JObject visual) ValidateVisual(visual);
                    Extract(root, refs, new());
                    count++;
                }
                if (count == 0) throw new InvalidDataException();
            }
            else throw new InvalidDataException();
            return [new ReportMeasureUsage { ReportName = name, MeasureRefs = refs.ToList() }];
        }
        catch (JsonException ex) { throw new InvalidDataException("Malformed report.", ex); }
    }

    /// <summary>Require recognizable projections when the visual declares a data query.</summary>
    private static void ValidateVisual(JObject visual)
    {
        if (visual["query"] == null)
        {
            if (Text(visual["visualType"]) is not ("textbox" or "shape" or "image" or "actionButton"))
                throw new InvalidDataException();
            return;
        }
        if (visual.SelectToken("query.queryState") is not JObject state || !state.HasValues)
            throw new InvalidDataException();
        foreach (var role in state.Properties())
        {
            if (role.Value is not JObject data || data["projections"] is not JArray projections)
                throw new InvalidDataException();
            foreach (var projection in projections)
                if (projection is not JObject item || item["field"] is not JObject field || !field.HasValues)
                    throw new InvalidDataException();
        }
    }

    /// <summary>Reject duplicate properties to avoid losing references.</summary>
    private static JObject Parse(string text) => JObject.Parse(text,
        new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

    /// <summary>Require nonblank string values for identifiers.</summary>
    private static string? Text(JToken? value) =>
        value?.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string?)value) ? (string?)value : null;

    /// <summary>Resolve aliases within their individual legacy visual scopes.</summary>
    private static void ReadLegacy(JObject root, HashSet<string> refs)
    {
        if (root["sections"] is not JArray sections || sections.Count == 0) throw new InvalidDataException();
        foreach (var page in sections)
        {
            if (page is not JObject section || section["visualContainers"] is not JArray visuals)
                throw new InvalidDataException();
            foreach (var entry in visuals)
            {
                if (entry is not JObject item) throw new InvalidDataException();
                var config = item["config"] as JObject ?? Parse(Text(item["config"]) ?? throw new InvalidDataException());
                if (config["singleVisualGroup"] is JObject && config["singleVisual"] == null) continue;
                if (config["singleVisual"] is not JObject visual) throw new InvalidDataException();
                if (visual["prototypeQuery"] == null && Text(visual["visualType"]) is ("textbox" or "shape" or "image" or "actionButton") && item["query"] == null)
                {
                    Extract(config, refs, new());
                    continue;
                }
                if (visual["prototypeQuery"] is not JObject query || query["Select"] is not JArray)
                    throw new InvalidDataException();
                var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (query["From"] is JArray sources)
                    foreach (var source in sources.OfType<JObject>())
                        if (Text(source["Name"]) is string alias && Text(source["Entity"]) is string entity)
                            aliases[alias] = entity;
                Extract(config, refs, aliases);
            }
        }
    }

    /// <summary>Walk nested projections, including measures inside conditional formatting.</summary>
    private static void Extract(JObject root, HashSet<string> refs, Dictionary<string, string> aliases)
    {
        foreach (var property in root.Descendants().OfType<JProperty>().Where(p => p.Name == "Measure"))
        {
            if (property.Value is not JObject measure ||
                measure.SelectToken("Expression.SourceRef") is not JObject source ||
                Text(measure["Property"]) is not string name) throw new InvalidDataException();
            var table = Text(source["Entity"]);
            if (table == null && Text(source["Source"]) is string alias) aliases.TryGetValue(alias, out table);
            if (table == null) throw new InvalidDataException();
            refs.Add($"{table}.{name}");
        }
    }
}
