using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>Renders a <see cref="BuildReport"/> as text or JSON; numbers use the invariant culture.</summary>
public static class ReportFormatter
{
    /// <summary>Renders the report as text with the sections Slow targets, Repeated builds and Warnings.</summary>
    /// <param name="report">The report.</param>
    /// <returns>The text, with LF line endings.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="report"/> is null.</exception>
    public static string ToText(BuildReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var text = new StringBuilder();
        text.Append("Slow targets\n");
        AppendSlowTargets(text, report.SlowTargets);
        text.Append("\nRepeated builds\n");
        AppendRepeatedBuilds(text, report.RepeatedBuilds);
        text.Append("\nWarnings\n");
        AppendWarnings(text, report.Warnings);
        return text.ToString();
    }

    /// <summary>Renders the report as JSON with the keys slowTargets, repeatedBuilds and warnings.</summary>
    /// <param name="report">The report.</param>
    /// <returns>A single-line JSON document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="report"/> is null.</exception>
    public static string ToJson(BuildReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            WriteSlowTargets(writer, report.SlowTargets);
            WriteRepeatedBuilds(writer, report.RepeatedBuilds);
            WriteWarnings(writer, report.Warnings);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string Ms(TimeSpan value)
    {
        return value.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture);
    }

    private static string Flatten(string text)
    {
        return text.Replace('\r', ' ').Replace('\n', ' ');
    }

    private static void AppendSlowTargets(StringBuilder text, IReadOnlyList<SlowTarget> targets)
    {
        if (targets.Count == 0)
        {
            text.Append("  (none)\n");
        }
        foreach (var target in targets)
        {
            var own = Ms(target.OwnTime);
            var total = Ms(target.TotalTime);
            text.Append(string.Create(
                CultureInfo.InvariantCulture,
                $"  {own,10} ms  {Flatten(target.Name)}  (runs {target.Executions}, total {total} ms)\n"));
        }
    }

    private static void AppendRepeatedBuilds(StringBuilder text, IReadOnlyList<RepeatedBuild> builds)
    {
        if (builds.Count == 0)
        {
            text.Append("  (none)\n");
        }
        foreach (var build in builds)
        {
            text.Append(string.Create(
                CultureInfo.InvariantCulture,
                $"  {Flatten(build.Project)}: {build.Builds} builds, {build.PropertySets.Count} property sets\n"));
            for (var i = 0; i < build.PropertySets.Count; i++)
            {
                var set = FormatSet(build.PropertySets[i]);
                text.Append(string.Create(CultureInfo.InvariantCulture, $"    set {i + 1}: {set}\n"));
            }
            foreach (var difference in build.Differences)
            {
                var values = string.Join(" | ", difference.Values.Select(v => v is null ? "(unset)" : Flatten(v)));
                text.Append(string.Create(CultureInfo.InvariantCulture, $"    differs: {difference.Name} = {values}\n"));
            }
        }
    }

    private static string FormatSet(IReadOnlyDictionary<string, string> set)
    {
        if (set.Count == 0)
        {
            return "(no global properties)";
        }
        var pairs = set
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => kv.Key + "=" + Flatten(kv.Value));
        return string.Join("; ", pairs);
    }

    private static void AppendWarnings(StringBuilder text, IReadOnlyList<WarningGroup> groups)
    {
        if (groups.Count == 0)
        {
            text.Append("  (none)\n");
        }
        foreach (var group in groups)
        {
            var code = group.Code.Length == 0 ? "(no code)" : group.Code;
            var projects = string.Join(", ", group.Projects);
            text.Append(string.Create(
                CultureInfo.InvariantCulture,
                $"  {code} x{group.Count} [{projects}]: {Flatten(group.Message)}\n"));
        }
    }

    private static void WriteSlowTargets(Utf8JsonWriter writer, IReadOnlyList<SlowTarget> targets)
    {
        writer.WriteStartArray("slowTargets");
        foreach (var target in targets)
        {
            writer.WriteStartObject();
            writer.WriteString("name", target.Name);
            writer.WriteNumber("executions", target.Executions);
            writer.WriteNumber("ownMs", target.OwnTime.TotalMilliseconds);
            writer.WriteNumber("totalMs", target.TotalTime.TotalMilliseconds);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteRepeatedBuilds(Utf8JsonWriter writer, IReadOnlyList<RepeatedBuild> builds)
    {
        writer.WriteStartArray("repeatedBuilds");
        foreach (var build in builds)
        {
            writer.WriteStartObject();
            writer.WriteString("project", build.Project);
            writer.WriteNumber("builds", build.Builds);
            writer.WriteStartArray("propertySets");
            foreach (var set in build.PropertySets)
            {
                writer.WriteStartObject();
                foreach (var pair in set.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                {
                    writer.WriteString(pair.Key, pair.Value);
                }
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteStartArray("differences");
            foreach (var difference in build.Differences)
            {
                writer.WriteStartObject();
                writer.WriteString("name", difference.Name);
                writer.WriteStartArray("values");
                foreach (var value in difference.Values)
                {
                    if (value is null)
                    {
                        writer.WriteNullValue();
                    }
                    else
                    {
                        writer.WriteStringValue(value);
                    }
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteWarnings(Utf8JsonWriter writer, IReadOnlyList<WarningGroup> groups)
    {
        writer.WriteStartArray("warnings");
        foreach (var group in groups)
        {
            writer.WriteStartObject();
            writer.WriteString("code", group.Code);
            writer.WriteString("message", group.Message);
            writer.WriteNumber("count", group.Count);
            writer.WriteStartArray("projects");
            foreach (var project in group.Projects)
            {
                writer.WriteStringValue(project);
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }
}
