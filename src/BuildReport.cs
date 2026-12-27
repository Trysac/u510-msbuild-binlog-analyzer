namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>A target name with its summed times.</summary>
/// <param name="Name">The target name.</param>
/// <param name="OwnTime">The time spent in the target itself, without child targets, summed over all executions.</param>
/// <param name="TotalTime">The elapsed time including child targets, summed over all executions.</param>
/// <param name="Executions">How many times the target ran.</param>
public sealed record SlowTarget(string Name, TimeSpan OwnTime, TimeSpan TotalTime, int Executions);

/// <summary>A global property whose value differs between the builds of one project.</summary>
/// <param name="Name">The property name.</param>
/// <param name="Values">The value in each property set, in the order of the sets; null when the set lacks the property.</param>
public sealed record PropertyDifference(string Name, IReadOnlyList<string?> Values);

/// <summary>A project that was built with at least two different sets of global properties.</summary>
/// <param name="Project">The project file.</param>
/// <param name="Builds">The number of builds of the project.</param>
/// <param name="PropertySets">The distinct sets of global properties.</param>
/// <param name="Differences">The properties that differ between the sets.</param>
public sealed record RepeatedBuild(
    string Project,
    int Builds,
    IReadOnlyList<IReadOnlyDictionary<string, string>> PropertySets,
    IReadOnlyList<PropertyDifference> Differences);

/// <summary>Warnings with the same code and message.</summary>
/// <param name="Code">The warning code, empty when there is none.</param>
/// <param name="Message">The warning text.</param>
/// <param name="Count">How many times the warning was logged.</param>
/// <param name="Projects">The names of the projects that logged it, sorted.</param>
public sealed record WarningGroup(string Code, string Message, int Count, IReadOnlyList<string> Projects);

/// <summary>The result of an analysis.</summary>
/// <param name="SlowTargets">Targets ordered by own time, longest first, ties by name.</param>
/// <param name="RepeatedBuilds">Projects built with different global properties, ordered by project.</param>
/// <param name="Warnings">Warning groups ordered by count (largest first), then code and message.</param>
public sealed record BuildReport(
    IReadOnlyList<SlowTarget> SlowTargets,
    IReadOnlyList<RepeatedBuild> RepeatedBuilds,
    IReadOnlyList<WarningGroup> Warnings);
