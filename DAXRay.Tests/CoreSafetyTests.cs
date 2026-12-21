// @decision Exercise real filesystem traversal and both supported report layouts.
using DAXRay.Core.Analysis;
using DAXRay.Core.Models;
using DAXRay.Core.Parsers;
using DAXRay.Core.Utils;

namespace DAXRay.Tests;

public sealed class CoreSafetyTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine("tmp", Guid.NewGuid().ToString())).FullName;

    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void ReadsEnhancedProjections()
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "definition/pages/p/visuals/v")).FullName;
        File.WriteAllText(Path.Combine(folder, "visual.json"), """
            {"visual":{"query":{"queryState":{"Y":{"projections":[
              {"field":{"Measure":{"Expression":{"SourceRef":{"Entity":"Sales"}},"Property":"Profit"}}}
            ]}}}}}
            """);
        var usage = Assert.Single(new ReportParser().ParseFromDirectory(root));
        Assert.Equal("Sales.Profit", Assert.Single(usage.MeasureRefs));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"queryState":[]}""")]
    public void RejectsUnsupportedQueries(string query)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "definition/pages/p/visuals/v")).FullName;
        File.WriteAllText(Path.Combine(folder, "visual.json"), "{\"visual\":{\"query\":" + query + "}}");
        Assert.Throws<InvalidDataException>(() => new ReportParser().ParseFromDirectory(root).ToList());
    }

    [Fact]
    public void ResolvesLegacyAliases()
    {
        File.WriteAllText(Path.Combine(root, "report.json"), """
            {"sections":[{"visualContainers":[{"config":{"singleVisual":{"prototypeQuery":{
              "From":[{"Name":"s","Entity":"Sales"}],
              "Select":[{"Measure":{"Expression":{"SourceRef":{"Source":"s"}},"Property":"Profit"}}]
            }}}}]}]}
            """);
        var usage = Assert.Single(new ReportParser().ParseFromDirectory(root));
        Assert.Equal("Sales.Profit", Assert.Single(usage.MeasureRefs));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{")]
    [InlineData("""{"sections":[{"visualContainers":[{"config":"bad"}]}]}""")]
    public void InvalidReportsCannotProduceEmptyEvidence(string json)
    {
        File.WriteAllText(Path.Combine(root, "report.json"), json);
        Assert.Throws<InvalidDataException>(() => new ReportParser().ParseFromDirectory(root).ToList());
    }

    [Fact]
    public void RejectsOversizedFile()
    {
        var file = Path.Combine(root, "sales.tmdl");
        using (var stream = File.Create(file)) stream.SetLength(SafeFiles.MaxFileBytes + 1);
        Assert.Throws<IOException>(() => new TmdlParser().ParseFromDirectory(root).ToList());
    }

    [Fact]
    public void RejectsDirectoryCycle()
    {
        if (OperatingSystem.IsWindows()) return;
        Directory.CreateSymbolicLink(Path.Combine(root, "cycle"), root);
        Assert.Throws<IOException>(() => new SafeFiles().Files(root, "*").ToList());
    }

    [Fact]
    public void KeepsLiteralDifferencesAndWithholdsReferencedMeasures()
    {
        File.WriteAllText(Path.Combine(root, "sales.tmdl"), """
            table 'Sales'
                measure 'One' = "A B"
                measure Two = "AB"
                measure Profit = "[" & [One]
            """);
        var measures = new TmdlParser().ParseFromDirectory(root).ToList();
        Assert.Equal(3, measures.Count);
        var analyzer = new Analyzer();
        Assert.Empty(analyzer.FindDuplicates(measures));
        ReportMeasureUsage[] usages = [new() { MeasureRefs = ["Sales.Profit", "Sales.missing"] }];
        Assert.Equal("Sales.Two", Assert.Single(analyzer.FindUnusedMeasures(measures, usages)));
        Assert.Equal("Sales.missing", Assert.Single(analyzer.FindUnknownReferences(measures, usages).BrokenMeasures));
        Assert.Equal(1, analyzer.CountUsedMeasures(measures, usages));
    }
}
