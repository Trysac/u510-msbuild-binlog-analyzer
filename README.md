# msbuild-binlog-analyzer

Analyzes MSBuild binary logs to find slow targets, projects built more than once and repeated warnings, with text and JSON output. A binary log holds everything about a build but needs a viewer and patience; this tool reads the file and names the slowest targets, the projects that were built twice and the warnings that repeat.

The library reads logs with [MSBuild.StructuredLogger](https://www.nuget.org/packages/MSBuild.StructuredLogger) (version range >=2.3,<3). Out of scope: a graphical viewer, changes to the build and comparison of two logs.

## Installation

The package is not published. Install it from the repository:

```
git clone https://github.com/Trysac/u510-msbuild-binlog-analyzer
dotnet add <your project> reference u510-msbuild-binlog-analyzer/src/Library.csproj
```

## Usage

```csharp
using Trysac.MsbuildBinlogAnalyzer;

var report = BinlogAnalyzer.Analyze("build.binlog", new AnalyzerOptions { Top = 5 });
foreach (var target in report.SlowTargets)
{
    Console.WriteLine($"{target.Name}: {target.OwnTime.TotalMilliseconds:F1} ms");
}
foreach (var group in report.Warnings) Console.WriteLine($"{group.Code} x{group.Count}");
```

## Public API

- `BinlogAnalyzer.Analyze(string path, AnalyzerOptions options)`: reads a binary log and returns a `BuildReport`.
- `BinlogAnalyzer.Analyze(BuildModel)`: analyzes hand-made data, for example in tests.
- `BinlogAnalyzer.ReadModel(path)`: only reads the log into a `BuildModel`.
- `report.SlowTargets`: own time without child targets, longest first, ties by name.
- `report.RepeatedBuilds`: a project built with two or more different sets of global properties, with the sets and the difference. NuGet restore runs do not count; a multi-targeting project is reported, because its builds differ in `TargetFramework`.
- `report.Warnings`: grouped by code and message, with `Count` and the project names.
- `AnalyzerOptions.Top`: maximum number of slow targets (null keeps all).
- `AnalyzerOptions.MaxFileBytes`: largest accepted log in bytes (default 1 GiB).
- Errors are `BinlogAnalyzerException` with a stable `Code` (see `ErrorCodes`), for example `not_a_binlog`, `file_not_found`, `file_too_large`.
- Limits: `BuildModel.MaxEntries` (2,000,000) caps each collection of a model.

## Why not MSBuild Structured Log Viewer

The graphical viewer needs a person to open the log and search it. This library is a class library and a command that prints the slowest targets, repeated builds and repeated warnings in a form a script can read.

## Command line

```
binlog-analyzer build.binlog [--format text|json] [--top N] [--max-warnings N]
```

The text output has the sections `Slow targets`, `Repeated builds` and `Warnings`; `--format json` prints the keys `slowTargets`, `repeatedBuilds` and `warnings`. `--top` limits the slow targets (default 10). `--max-warnings 0` ends with exit code 1 when there is at least one warning group.

| Exit code | Meaning |
|---|---|
| 0 | Success |
| 1 | More warning groups than `--max-warnings` allows |
| 2 | Input or usage error, for example `file not found: missing.binlog` or `not a readable binary log` |

The project stays a class library. Build the executable with its own configuration and run it:

```
dotnet build src -c Cli -p:OutputType=Exe -p:UseAppHost=false -o out/cli
dotnet out/cli/Trysac.MsbuildBinlogAnalyzer.dll build.binlog --format json
```

A test runs exactly this build and starts the resulting DLL as a separate process.

To pack it as a .NET tool from the repository (prepared only; this command is not run by the tests and nothing is uploaded to a registry):

```
dotnet pack src -c Cli -p:OutputType=Exe -p:UseAppHost=false -p:PackAsTool=true -p:ToolCommandName=binlog-analyzer -o out/nupkg
```

## Security

See [docs/SECURITY.md](docs/SECURITY.md) for the threat model and its limits.

## How to verify

```
dotnet restore Library.sln --locked-mode
dotnet test Library.sln
dotnet run --project scripts/Check --
```

The tests use no network. Tests with real logs run `dotnet build -bl` on small fixture projects written to a temporary folder outside the repository.

## Development

See `AGENTS.md` and `docs/ARCHITECTURE.md`.

## License

MIT.
