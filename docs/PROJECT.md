# Project record

## Objective

Analyzes MSBuild binary logs to find slow targets, projects built more than once and repeated warnings, with text and JSON output.

## Scope

- In scope: the public API documented in [README.md](../README.md) (`BinlogAnalyzer`, `BuildModel`, `BuildReport`, the `binlog-analyzer` command), documented and tested.
- Out of scope: a graphical viewer, changes to the build, comparison of two logs, and anything that needs dependencies or I/O beyond reading the log without an accepted ADR.

## Timeline

| Date | Event                                                 |
| ---- | ----------------------------------------------------- |
| 2026 | Repository created from the factory utility template. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric                  | Value               |
| ----------------------- | ------------------- |
| Tokens (input / output) | 446491 / 115234     |
| Hours (human)           | pending measurement |
| Cost (USD)              | 0.8359              |
