using System.Globalization;

namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>One execution of a target.</summary>
/// <param name="Name">The target name.</param>
/// <param name="Project">The project file that ran the target.</param>
/// <param name="Duration">The elapsed time of the target including the targets it caused in other projects.</param>
/// <param name="ChildDuration">The part of <paramref name="Duration"/> spent in child targets.</param>
public sealed record TargetTiming(string Name, string Project, TimeSpan Duration, TimeSpan ChildDuration = default);

/// <summary>One build of a project with a set of global properties.</summary>
/// <param name="ProjectFile">The project file.</param>
/// <param name="GlobalProperties">The global properties of the build.</param>
public sealed record ProjectBuild(string ProjectFile, IReadOnlyDictionary<string, string> GlobalProperties)
{
    private const string RestoreSessionProperty = "MSBuildRestoreSessionId";

    /// <summary>Gets a value indicating whether this is a NuGet restore run, which never counts as a repeated build.</summary>
    public bool IsRestore
    {
        get
        {
            foreach (var key in GlobalProperties.Keys)
            {
                if (string.Equals(key, RestoreSessionProperty, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}

/// <summary>One logged warning.</summary>
/// <param name="Code">The warning code, empty when there is none.</param>
/// <param name="Message">The warning text.</param>
/// <param name="ProjectFile">The project file that logged it.</param>
public sealed record WarningRecord(string Code, string Message, string ProjectFile);

/// <summary>The facts of a build that the analysis needs, independent of the log format.</summary>
public sealed class BuildModel
{
    /// <summary>The largest number of entries accepted in each collection.</summary>
    public const int MaxEntries = 2_000_000;

    /// <summary>Initializes a model; the collections are copied.</summary>
    /// <param name="targets">The target executions.</param>
    /// <param name="projects">The project builds.</param>
    /// <param name="warnings">The warnings.</param>
    /// <exception cref="ArgumentException">A collection or an entry is null.</exception>
    /// <exception cref="BinlogAnalyzerException">A collection exceeds <see cref="MaxEntries"/>.</exception>
    public BuildModel(
        IEnumerable<TargetTiming> targets,
        IEnumerable<ProjectBuild> projects,
        IEnumerable<WarningRecord> warnings)
    {
        Targets = Copy(targets, nameof(targets));
        Projects = Copy(projects, nameof(projects));
        Warnings = Copy(warnings, nameof(warnings));
        if (Targets.Any(t => t.Name is null || t.Project is null)
            || Projects.Any(p => p.ProjectFile is null || p.GlobalProperties is null)
            || Warnings.Any(w => w.Code is null || w.Message is null || w.ProjectFile is null))
        {
            throw new ArgumentException("entries must not have null fields", nameof(targets));
        }
    }

    /// <summary>Gets the target executions.</summary>
    public IReadOnlyList<TargetTiming> Targets { get; }

    /// <summary>Gets the project builds.</summary>
    public IReadOnlyList<ProjectBuild> Projects { get; }

    /// <summary>Gets the warnings.</summary>
    public IReadOnlyList<WarningRecord> Warnings { get; }

    private static List<T> Copy<T>(IEnumerable<T> source, string name)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(source, name);
        var items = new List<T>();
        foreach (var item in source)
        {
            if (items.Count >= MaxEntries)
            {
                var message = string.Create(CultureInfo.InvariantCulture, $"{name} exceeds the limit of {MaxEntries} entries");
                throw BinlogAnalyzerException.Create(ErrorCodes.ModelTooLarge, message);
            }
            if (item is null)
            {
                throw new ArgumentException("entries must not be null", name);
            }
            items.Add(item);
        }
        return items;
    }
}
