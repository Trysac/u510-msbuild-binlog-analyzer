namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>The pure analysis of a build model.</summary>
internal static class ReportBuilder
{
    internal static BuildReport Build(BuildModel model, int? top)
    {
        var slow = SlowTargets(model.Targets);
        if (top is { } limit && slow.Count > limit)
        {
            slow.RemoveRange(limit, slow.Count - limit);
        }
        return new BuildReport(slow, RepeatedBuilds(model.Projects), Warnings(model.Warnings));
    }

    internal static string ProjectName(string projectFile)
    {
        var index = projectFile.AsSpan().LastIndexOfAny('/', '\\');
        return index < 0 ? projectFile : projectFile[(index + 1)..];
    }

    private static List<SlowTarget> SlowTargets(IReadOnlyList<TargetTiming> targets)
    {
        var totals = new Dictionary<string, TargetTotals>(StringComparer.Ordinal);
        foreach (var target in targets)
        {
            var own = target.Duration - target.ChildDuration;
            if (own < TimeSpan.Zero)
            {
                own = TimeSpan.Zero;
            }
            var total = target.Duration < TimeSpan.Zero ? TimeSpan.Zero : target.Duration;
            totals.TryGetValue(target.Name, out var current);
            totals[target.Name] = new TargetTotals(current.Own + own, current.Total + total, current.Runs + 1);
        }
        return totals
            .Select(kv => new SlowTarget(kv.Key, kv.Value.Own, kv.Value.Total, kv.Value.Runs))
            .OrderByDescending(s => s.OwnTime)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static List<RepeatedBuild> RepeatedBuilds(IReadOnlyList<ProjectBuild> projects)
    {
        var groups = new Dictionary<string, ProjectGroup>(StringComparer.Ordinal);
        foreach (var build in projects)
        {
            if (build.IsRestore)
            {
                continue;
            }
            if (!groups.TryGetValue(build.ProjectFile, out var group))
            {
                group = new ProjectGroup();
                groups[build.ProjectFile] = group;
            }
            group.Add(build.GlobalProperties);
        }
        var result = new List<RepeatedBuild>();
        foreach (var (file, group) in groups.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (group.Sets.Count < 2)
            {
                continue;
            }
            var sets = group.Sets.Values.ToList();
            result.Add(new RepeatedBuild(file, group.Builds, sets, Differences(sets)));
        }
        return result;
    }

    private static List<PropertyDifference> Differences(List<IReadOnlyDictionary<string, string>> sets)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var set in sets)
        {
            foreach (var key in set.Keys)
            {
                names.Add(key);
            }
        }
        var result = new List<PropertyDifference>();
        foreach (var name in names.OrderBy(n => n, StringComparer.Ordinal))
        {
            var values = new List<string?>();
            foreach (var set in sets)
            {
                values.Add(set.TryGetValue(name, out var value) ? value : null);
            }
            if (values.Distinct().Count() > 1)
            {
                result.Add(new PropertyDifference(name, values));
            }
        }
        return result;
    }

    private static List<WarningGroup> Warnings(IReadOnlyList<WarningRecord> warnings)
    {
        var groups = new Dictionary<(string Code, string Message), WarningTotals>();
        foreach (var warning in warnings)
        {
            var key = (warning.Code, warning.Message);
            if (!groups.TryGetValue(key, out var totals))
            {
                totals = new WarningTotals();
                groups[key] = totals;
            }
            totals.Count++;
            var name = ProjectName(warning.ProjectFile);
            if (name.Length > 0)
            {
                totals.Projects.Add(name);
            }
        }
        return groups
            .Select(g => new WarningGroup(
                g.Key.Code,
                g.Key.Message,
                g.Value.Count,
                g.Value.Projects.OrderBy(p => p, StringComparer.Ordinal).ToList()))
            .OrderByDescending(g => g.Count)
            .ThenBy(g => g.Code, StringComparer.Ordinal)
            .ThenBy(g => g.Message, StringComparer.Ordinal)
            .ToList();
    }

    private static string Canonical(IReadOnlyDictionary<string, string> properties)
    {
        var parts = properties
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => kv.Key.ToUpperInvariant() + "=" + kv.Value);
        return string.Join('\n', parts);
    }

    private readonly record struct TargetTotals(TimeSpan Own, TimeSpan Total, int Runs);

    private sealed class WarningTotals
    {
        public int Count { get; set; }

        public HashSet<string> Projects { get; } = new(StringComparer.Ordinal);
    }

    private sealed class ProjectGroup
    {
        public int Builds { get; private set; }

        public SortedDictionary<string, IReadOnlyDictionary<string, string>> Sets { get; } = new(StringComparer.Ordinal);

        public void Add(IReadOnlyDictionary<string, string> properties)
        {
            Builds++;
            var key = Canonical(properties);
            if (Sets.ContainsKey(key))
            {
                return;
            }
            var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in properties)
            {
                copy[pair.Key] = pair.Value;
            }
            Sets[key] = copy;
        }
    }
}
