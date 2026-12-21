// @decision Test both commands through the actual CLI entry point and real artifacts.
namespace DAXRay.Tests;

public sealed class CliTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine("tmp", Guid.NewGuid().ToString())).FullName;
    public void Dispose() => Directory.Delete(root, true);

    private string Put(string path, string content)
    {
        var file = Path.Combine(root, path);
        var parent = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(parent);
        File.WriteAllText(file, content);
        return parent;
    }

    private string Fixture(string folder)
    {
        var tables = Put($"{folder}/M.SemanticModel/definition/tables/t.tmdl",
            "table Sales\n  measure A = 123456\n  measure B = 123456\n");
        Put($"{folder}/M.SemanticModel/.platform", """{"config":{"logicalId":"id1"}}""");
        foreach (var report in new[] { "R", "S" })
        {
            var dir = $"{folder}/{report}.Report";
            Put($"{dir}/definition.pbir", """{"datasetReference":{"byPath":{"path":"../M.SemanticModel"}}}""");
            Put($"{dir}/.platform", """{"metadata":{"displayName":"hello\n##vso[marker]|<b>"}}""");
            Put($"{dir}/definition/pages/a/visuals/v/visual.json", """
                {"visual":{"query":{"queryState":{"Y":{"projections":[
                {"field":{"Measure":{"Expression":{"SourceRef":{"Entity":"Sales"}},"Property":"A"}}},
                {"field":{"Measure":{"Expression":{"SourceRef":{"Entity":"Sales"}},"Property":"Missing"}}}
                ]}}}}}
                """);
        }
        return tables;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsolatesResultsAndProtectsLogsAndArtifacts(bool all)
    {
        var tables = Fixture("a");
        Fixture("b");
        var output = Path.Combine(root, "output");
        string[] args = all ? ["orchestrate", root, output, "--redact-expressions"]
            : ["--models", tables, "--reports", Path.Combine(root, "a/R.Report"), "--output", output, "--redact-expressions"];
        using var log = new StringWriter();
        Assert.Equal(0, Cli.Run(args, log, log));
        Assert.DoesNotContain("##vso", log.ToString());
        var summary = File.ReadAllText(Path.Combine(output, "summary.md"));
        Assert.DoesNotContain("##vso", summary);
        Assert.DoesNotContain("<b>", summary);
        Assert.Contains("Sales.Missing", summary);
        Assert.Contains("**Used measures**: 1", summary);
        if (all)
        {
            Assert.Equal(2, Directory.GetDirectories(output).Length);
            Assert.Contains("id1", File.ReadAllText(Path.Combine(output, "M.SemanticModel", "coverage.json")));
            Assert.Contains("✅ | ✅ | 2", summary);
        }
        foreach (var path in Directory.GetFiles(output, "*", SearchOption.AllDirectories))
            Assert.DoesNotContain("123456", File.ReadAllText(path));
        Assert.Equal(2, Cli.Run(args, log, log));
    }

    [Fact]
    public void MissingLayoutWithholdsCandidates()
    {
        var tables = Fixture("a");
        var output = Path.Combine(root, "output");
        using var log = new StringWriter();
        Assert.Equal(3, Cli.Run(["--models", tables, "--reports", root, "--output", output, "--quiet"], log, log));
        Assert.Equal("[]", File.ReadAllText(Path.Combine(output, "unused_measures.json")));
        Assert.Contains("Incomplete", log.ToString());
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--reports")]
    public void RejectsIncompleteOptions(string flag) =>
        Assert.Equal(2, Cli.Run(["--models", root, flag], TextWriter.Null, TextWriter.Null));
}
