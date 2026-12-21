# DAXRay

DAXRay scans Power BI TMDL semantic models and reports for direct visual references, possible unused measures, duplicate expressions and unknown references. Review candidates manually before changing a model. External consumers, filters and indirect dependencies may be missing.

## Run locally

Build with the .NET 10 SDK. Framework-dependent deployments require the .NET 10 runtime. Use a fresh output directory for each run.

~~~sh
dotnet test DAXRay.sln
dotnet run --project DAXRay -- --models ./Sales.SemanticModel/definition/tables --reports ./Sales.Report --output ./single-results
dotnet run --project DAXRay -- orchestrate ./solution ./all-results --quiet --redact-expressions
~~~

Single mode requires both directories. Orchestration defaults to the current directory and resolves relative definition.pbir byPath bindings. Both modes default to ./output. Use --help for syntax. Quiet mode suppresses informational output. Redaction removes measure expressions, descriptions and display folders from definitions and duplicate groups. Names and identifiers remain visible.

## Interpreting results

| Exit | Meaning |
| --- | --- |
| 0 | Scan completed within the supported scope |
| 1 | Scan or write failed. Discard any partial output |
| 2 | Invalid arguments, paths or nonempty output directory |
| 3 | Incomplete analysis. Review coverage.json. Affected models have no candidates exported |

The output contains summary.md and six JSON files per model. In orchestration mode, duplicate model or report names receive numeric suffixes.

- coverage.json records logical ID when available, scope, completeness and diagnostics.
- all_measures.json contains parsed definitions.
- measures_by_report.json lists references from supported legacy report.json visuals or enhanced PBIR visual.json files.
- unknown_references.json reports unresolved measure names.
- unused_measures.json lists review candidates. The analyzer conservatively excludes bracketed references in measure expressions, including some false matches in strings or comments. It does not resolve a complete dependency graph.
- duplicates.json groups matching expressions within a table.

Missing or unsupported reports, unresolved bindings and zero known direct references suppress candidates. A single unresolved binding affects every model in a scan. Unknown references can coexist with recognized ones. Coverage describes the scanned layouts only. Heatmaps above 250,000 cells are omitted.

## Pipeline safeguards

Run a trusted build on an immutable checkout of regular files with minimal permissions, resource limits and a timeout. Keep secrets away from untrusted jobs. Use a private, new output path outside the checkout and publish artifacts only after checking the exit code. Restrict access and retention because even redacted names can contain business information. Console messages omit repository metadata. Treat artifacts as untrusted data.

The scanner rejects links, directory depth above 32, files above 16 MiB, total reads above 128 MiB and more than 100,000 directory entries across traversals. Repeated scans count against these budgets. Concurrent filesystem changes are unsupported.
