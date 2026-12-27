# Read binary logs with MSBuild.StructuredLogger into a neutral build model

Status: accepted (generated, pending human review)

## Context

The tool must find slow targets, projects built with different global properties and repeated warnings from a .binlog file, without a viewer. The binary log format is versioned and undocumented for direct parsing. The analysis rules (own time without child targets, restore exclusion, grouping) must be testable with exact numbers, which real builds cannot give.

## Decision

Read the log with MSBuild.StructuredLogger (BinaryLog.ReadBuild) and convert its node tree into an immutable BuildModel of target timings, project builds with global properties and warnings. A pure, internal ReportBuilder turns the model into a BuildReport. The tree is walked with explicit stacks. Own time is a target's duration minus the durations of its nearest nested targets. Targets are aggregated by name, restore runs are recognised by the MSBuildRestoreSessionId global property, and warnings are grouped by code and message. The command line is the public Cli.Run; the executable is the same class-library project built in its own configuration with a Main in Program.cs.

## Consequences

The log format is handled by a maintained library, and all analysis rules are tested with hand-made models and exact times. Tests that use real logs build small plain .proj fixtures in a temporary folder. The reader loads the whole log into memory, so a file size limit (default 1 GiB) guards it. Multi-targeting projects are reported as repeated builds because their builds differ in global properties. Aggregating targets by name hides which project was slow; the per-execution data stays in the BuildModel.
