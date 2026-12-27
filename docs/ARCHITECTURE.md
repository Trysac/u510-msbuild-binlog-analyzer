# Architecture

`Trysac.MsbuildBinlogAnalyzer` analyzes MSBuild binary logs (`.binlog`). It finds the slowest targets, the projects that were built more than once with different global properties and the warnings that repeat.

## Layers

| Part | Role |
|---|---|
| `BinlogAnalyzer` | Public entry point. `Analyze(path)` reads a log, `Analyze(BuildModel)` analyzes a model, `ReadModel(path)` only reads. |
| `BuildModel` | Neutral, immutable facts of a build: `TargetTiming`, `ProjectBuild`, `WarningRecord`. Hand-made models make the analysis testable without a log. |
| `ReportBuilder` (internal) | Pure analysis of a model into a `BuildReport`. No I/O. |
| `BuildReport` | Result: `SlowTargets`, `RepeatedBuilds`, `Warnings`. |
| `ReportFormatter` | Text and JSON rendering, invariant culture. |
| `Cli` / `Program` | The `binlog-analyzer` command. `Cli.Run(args, stdout, stderr)` returns the exit code. |

Only `BinlogAnalyzer.ReadModel` touches `MSBuild.StructuredLogger`. It walks the tree of the log with an explicit stack, so deep project nesting cannot overflow the call stack.

## Rules of the analysis

- **Slow targets.** Own time is the time of a target minus the time of the targets nested in it (targets run by projects it builds through the MSBuild task). It is never negative. Executions of the same target name are summed. Order: own time descending, then name (ordinal). `Top` keeps the first N.
- **Repeated builds.** Builds of one project file are compared by their global properties (names compared ignoring case, values exactly). Two or more different sets make a `RepeatedBuild` with all distinct sets and the properties whose values differ (null when a set lacks the property). Builds with the global property `MSBuildRestoreSessionId` are restore runs and are ignored. A multi-targeting project is therefore reported too, because its outer build and its inner builds have different global properties.
- **Warnings.** Grouped by code and message. `Count` is the number of occurrences, `Projects` the sorted distinct project file names. Only warnings logged inside a project build are counted. Groups are ordered by count (largest first), then code and message.

## Limits and errors

- `AnalyzerOptions.MaxFileBytes` (default 1 GiB) limits the size of a log; `BuildModel.MaxEntries` (2,000,000) limits each collection of a model.
- A file must start with the gzip signature before the reader opens it; everything the reader rejects becomes `not_a_binlog`.
- Every failure is a `BinlogAnalyzerException` with a stable `Code` from `ErrorCodes`. Messages are at most 200 characters.

## Command line

`binlog-analyzer <file.binlog> [--format text|json] [--top N] [--max-warnings N]`

Exit codes: `0` success, `1` more warning groups than `--max-warnings` allows, `2` input or usage error (missing file, a folder given as file, not a binary log, bad arguments). The project stays a class library. `src/Program.cs` holds `Main`; the executable is the same project built with its own configuration (`-c Cli -p:OutputType=Exe`).

## Tests

Unit tests use hand-made models. Tests with real logs build a fixture of plain `.proj` files (no package references) in a temporary folder outside the repository with `dotnet build -bl`. One test builds the command and starts it as a separate process. FsCheck properties compare the slow target order with a naive version.
