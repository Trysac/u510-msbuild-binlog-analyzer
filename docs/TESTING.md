# Testing

## Running

```sh
dotnet test Library.sln                # xUnit and FsCheck tests
dotnet run --project scripts/Check --  # every gate, as CI and the factory run it
```

## Tests that exist

- `tests/BuildModelAnalysisTests.cs`: analysis of hand-made `BuildModel` values, including the slow target order (30, 20 and 10 ms gives that exact order).
- `tests/AnalysisPropertiesTests.cs`: FsCheck properties of the analysis, such as the slow target order compared with a naive version.
- `tests/BinlogFileTests.cs`: builds a fixture of plain `.proj` files in a temporary folder with `dotnet build -bl` and reads the resulting log.
- `tests/CliTests.cs`: the `Cli.Run` exit codes, output sections and JSON keys.
- `tests/CliProcessTests.cs`: builds the command with `-c Cli -p:OutputType=Exe` and starts the resulting DLL as a separate process, asserting exit code and output.
- `tests/ReportFormatterTests.cs`: text and JSON rendering.
- `tests/SampleBuild.cs` and `tests/ProcessRunner.cs`: shared helpers for the fixtures and the process tests.

## Policy

- Line coverage of the library (measured by coverlet) must stay at or above 80 %; the gate fails below it.
- Tests exercise the public API and assert returned values, thrown exceptions and their messages.
- Property tests (FsCheck `[Property]`) state invariants.
- Each bug fix starts with a failing test that reproduces it.
- Tests are deterministic: no network, no wall clock, no dependence on test order.

## Tiers

- Local tier: unit and property tests, plus the fixture-based tests above.
- CI tier: conformance that needs an external tool or a download is marked with `[Trait("Category", "conformance")]`. The CI `conformance` job sets `FABRICA_CI=1` and runs the full suite.

## Layout

Tests live in `tests/` in the namespace `Trysac.MsbuildBinlogAnalyzer.Tests`, one `*Tests.cs` class per area. Fixtures are written to a temporary folder outside the repository at test time and are never committed.
