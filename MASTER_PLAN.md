# DAXRay master plan

## Active initiative — Run .NET 10 tests on pushes and pull requests

Use GitHub Actions to restore the solution and run the complete .NET 10 test suite in Release mode on every push and pull request. Limit repository permissions to read access.

Validate the workflow locally and run the equivalent Release tests with cached packages. Record local results separately from any future hosted run.

## Verified locally — Upgrade all projects to .NET 10

Core, CLI and Tests target `net10.0`. The offline Release build with SDK 10.0.403 produced zero warnings and errors. The CLI host trace confirmed runtime 10.0.14.

All 18 tests passed. Thirteen local fixture runs confirmed both modes accepted legacy and PBIR inputs, reported incomplete coverage for missing or malformed reports and rejected linked or excessively deep input in orchestration mode.

## Verified locally — Safe analysis of Power BI projects

Baseline `97ddfad`. The CLI must distinguish missing evidence from evidence of non-use. Treat repository content as untrusted in both local and pipeline runs.

This local backlog lists tasks in priority order with acceptance criteria for each.

### Phase 1 — Security and reliability

#### P0 — Protect pipeline logs, Markdown and exported definitions

- Verify both commands with adversarial names containing line breaks, pipeline command markers, Markdown delimiters and HTML. No input can create a log command or alter report structure.
- Provide quiet execution and expression redaction covering all artifacts, including duplicate groups. Document artifact permissions and pipeline isolation.

#### P0 — Bound filesystem access and reject unsafe inputs

- Limit traversal depth, file sizes and aggregate processing. Avoid following links outside the intended roots and guard output writes. Exercise limits and links with real filesystem fixtures.
- Surface skipped or rejected files with safe diagnostics. Avoid publishing successful results from failed scans.

#### P1 — Validate CLI arguments and restore test project hygiene

- Verify defaults, missing values, unknown options and invalid paths before writing. Document exit codes and test both invocation modes.
- Correct the Core test reference, remove tracked user settings and ignore local artifacts. Run the solution tests and transitive NuGet audit.

### Phase 2 — Correctness

#### P0 — Report incomplete coverage and support PBIR visual files

- Test legacy report.json and enhanced PBIR with known references. Missing bindings, malformed visuals, unsupported layouts and absent reports must never silently yield a confident unused list.
- Carry coverage through JSON, Markdown and CLI status. Label direct-reference gaps as candidates only. Remove any promise of safe deletion.

#### P1 — Resolve report bindings once and isolate model outputs

- Read metadata from the actual .platform file, resolve path bindings once per report and test repeated model and report names in different directories without overwriting or conflating results.

#### P1 — Reconcile counts and protect DAX literals

- Count distinct known measures consistently, report unknown references in both modes and preserve literal differences during duplicate detection. Cover each behavior with regression tests.

## Future phases

3. **Dependency analysis** — Resolve indirect measure usage with a cycle-safe dependency graph. Validate chains, cycles and unresolved expressions before increasing confidence in removal candidates.
4. **Continuous verification** — Run solution tests, end-to-end fixtures and dependency checks on the target runtime in CI. Publish coverage and test diagnostics.
5. **Quality gates** — Add configurable thresholds, baseline comparison and SARIF export with documented compatibility and exit-code tests.

## Decision log

- Keep the Core and CLI split. Share analysis and safety policies across both invocation modes to prevent divergent results.
- Require independent verification with live CLI output and documented coverage gaps before integration. Update this record at phase boundaries.

## Completed initiatives

### Phases 1 and 2 — Local verification

- Delivered bounded input traversal, safe console and Markdown output, optional expression redaction, argument validation and protection for nonempty output directories.
- Added legacy and PBIR direct visual analysis, coverage diagnostics, distinct model outputs and corrected reference counts and duplicate grouping.
- Offline build produced zero warnings and errors. All 18 tests passed on native .NET 8.0.4. Seventeen live CLI runs exercised both modes, including unmatched references and output preservation.
- Incomplete fixture scans returned exit 3 with empty candidate lists. Complete scans still require manual review of indirect dependencies.
- Verification used synthetic local fixtures on macOS arm64. Real projects, Azure agents, cross-platform behavior and aggregate resource stress remain unverified.
