// @decision Only fixed messages and numeric counts reach pipeline logs.
using DAXRay.Core;
using DAXRay.Core.Utils;

return Cli.Run(args, Console.Out, Console.Error);

public static class Cli
{
    /// <summary>Validate arguments before scanning or writing any artifacts.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is ["--help"])
        {
            output.WriteLine("DAXRay [orchestrate [ROOT [OUTPUT]] | --models TABLES --reports REPORT [--output OUTPUT]] [--quiet] [--redact-expressions]");
            return 0;
        }
        try
        {
            var options = Parse(args);
            SafeFiles.EnsureNoLinks(options.Output);
            if (File.Exists(options.Output) || Directory.Exists(options.Output) &&
                Directory.EnumerateFileSystemEntries(options.Output).Any())
            {
                error.WriteLine("Choose a new or empty output directory.");
                return 2;
            }

            var scanner = new Orchestrator();
            var results = options.Report == null
                ? scanner.AnalyzeAll(options.Input).ToList()
                : new List<ModelAnalysisResult> { scanner.AnalyzeSingle(options.Input, options.Report) };
            Artifacts.Write(results, options.Output, options.Redact);
            if (!options.Quiet) output.WriteLine($"Models analyzed: {results.Count}. Measures: {results.Sum(r => r.Measures.Count)}.");
            if (results.All(r => r.IsComplete)) return 0;
            error.WriteLine("Incomplete analysis. Review coverage.json for each model.");
            return 3;
        }
        catch (ArgumentException)
        {
            error.WriteLine("Invalid arguments or paths. See --help.");
            return 2;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
            or Newtonsoft.Json.JsonException or InvalidOperationException or NotSupportedException
            or System.Text.RegularExpressions.RegexMatchTimeoutException or FormatException)
        {
            error.WriteLine("Analysis failed. Check input format, permissions, links, scan limits and output location. Discard partial artifacts.");
            return 1;
        }
    }

    private record Options(string Input, string? Report, string Output, bool Quiet, bool Redact);

    /// <summary>Keep positional orchestration and named single-model arguments separate.</summary>
    private static Options Parse(string[] args)
    {
        var all = args.FirstOrDefault()?.Equals("orchestrate", StringComparison.OrdinalIgnoreCase) == true;
        var flags = new HashSet<string>();
        var paths = new Dictionary<string, string>();
        var positional = new List<string>();
        for (int i = all ? 1 : 0; i < args.Length; i++)
        {
            var token = args[i];
            if (token is "--quiet" or "--redact-expressions")
            {
                if (!flags.Add(token)) throw new ArgumentException();
            }
            else if (all) positional.Add(ValidPath(token));
            else if (token is "--models" or "--reports" or "--output" && ++i < args.Length)
                paths.Add(token, ValidPath(args[i]));
            else throw new ArgumentException();
        }
        if (positional.Count > 2 || !all && (!paths.ContainsKey("--models") || !paths.ContainsKey("--reports")))
            throw new ArgumentException();
        var input = all ? positional.FirstOrDefault() ?? "." : paths["--models"];
        var report = paths.GetValueOrDefault("--reports");
        if (!Directory.Exists(input) || report != null && !Directory.Exists(report)) throw new ArgumentException();
        return new(input, report, positional.ElementAtOrDefault(1) ?? paths.GetValueOrDefault("--output") ?? "./output",
            flags.Contains("--quiet"), flags.Contains("--redact-expressions"));
    }

    /// <summary>Never consume another option as a missing path.</summary>
    private static string ValidPath(string token) =>
        string.IsNullOrWhiteSpace(token) || token.StartsWith('-') ? throw new ArgumentException() : Path.GetFullPath(token);
}
