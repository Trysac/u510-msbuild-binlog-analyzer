using Microsoft.Build.Logging.StructuredLogger;

namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>Analyzes MSBuild binary logs (<c>.binlog</c>) and build models.</summary>
public static class BinlogAnalyzer
{
    /// <summary>The default size limit of a binary log: 1 GiB.</summary>
    public const long DefaultMaxFileBytes = 1L << 30;

    private const int MaxShownPath = 100;

    /// <summary>Reads a binary log and analyzes it.</summary>
    /// <param name="path">The path of the <c>.binlog</c> file.</param>
    /// <param name="options">Optional limits; null uses the defaults.</param>
    /// <returns>The report.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="BinlogAnalyzerException">The file is missing, a folder, too large, unreadable or not a binary log, or an option is invalid.</exception>
    public static BuildReport Analyze(string path, AnalyzerOptions? options = null)
    {
        var effective = Validate(options);
        var model = ReadModel(path, effective);
        return ReportBuilder.Build(model, effective.Top);
    }

    /// <summary>Analyzes a build model.</summary>
    /// <param name="model">The model.</param>
    /// <param name="options">Optional limits; null uses the defaults.</param>
    /// <returns>The report.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    /// <exception cref="BinlogAnalyzerException">An option is invalid.</exception>
    public static BuildReport Analyze(BuildModel model, AnalyzerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        var effective = Validate(options);
        return ReportBuilder.Build(model, effective.Top);
    }

    /// <summary>Reads a binary log into a build model.</summary>
    /// <param name="path">The path of the <c>.binlog</c> file.</param>
    /// <param name="options">Optional limits; null uses the defaults.</param>
    /// <returns>The model.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="BinlogAnalyzerException">The file is missing, a folder, too large, unreadable or not a binary log, or an option is invalid.</exception>
    public static BuildModel ReadModel(string path, AnalyzerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        var effective = Validate(options);
        var shown = BinlogAnalyzerException.Shorten(path, MaxShownPath);
        if (Directory.Exists(path))
        {
            throw BinlogAnalyzerException.Create(ErrorCodes.IsDirectory, "path is a directory, expected a file: " + shown);
        }
        if (!File.Exists(path))
        {
            throw BinlogAnalyzerException.Create(ErrorCodes.FileNotFound, "file not found: " + shown);
        }
        CheckFile(path, shown, effective.MaxFileBytes);
        return ToModel(LoadBuild(path, shown));
    }

    private static AnalyzerOptions Validate(AnalyzerOptions? options)
    {
        var effective = options ?? new AnalyzerOptions();
        if (effective.Top is < 1)
        {
            throw BinlogAnalyzerException.Create(ErrorCodes.InvalidOption, "Top must be at least 1");
        }
        if (effective.MaxFileBytes < 1)
        {
            throw BinlogAnalyzerException.Create(ErrorCodes.InvalidOption, "MaxFileBytes must be at least 1");
        }
        return effective;
    }

    private static void CheckFile(string path, string shown, long maxBytes)
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > maxBytes)
            {
                throw BinlogAnalyzerException.Create(ErrorCodes.FileTooLarge, "file is larger than the limit: " + shown);
            }
            var header = new byte[2];
            var read = stream.ReadAtLeast(header, 2, throwOnEndOfStream: false);
            if (read < 2 || header[0] != 0x1F || header[1] != 0x8B)
            {
                throw NotReadable(shown, null);
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            throw BinlogAnalyzerException.Create(ErrorCodes.Unreadable, "cannot read file: " + shown, ex);
        }
        catch (IOException ex)
        {
            throw BinlogAnalyzerException.Create(ErrorCodes.Unreadable, "cannot read file: " + shown, ex);
        }
    }

    private static BinlogAnalyzerException NotReadable(string shown, Exception? inner)
    {
        return BinlogAnalyzerException.Create(ErrorCodes.NotBinaryLog, "not a readable binary log: " + shown, inner);
    }

    private static Build LoadBuild(string path, string shown)
    {
        Build? build;
        try
        {
            build = BinaryLog.ReadBuild(path);
        }
        catch (InvalidDataException ex)
        {
            throw NotReadable(shown, ex);
        }
        catch (IOException ex)
        {
            throw NotReadable(shown, ex);
        }
        catch (NotSupportedException ex)
        {
            throw NotReadable(shown, ex);
        }
        catch (ArgumentException ex)
        {
            throw NotReadable(shown, ex);
        }
        catch (InvalidOperationException ex)
        {
            throw NotReadable(shown, ex);
        }
        catch (FormatException ex)
        {
            throw NotReadable(shown, ex);
        }
        catch (OverflowException ex)
        {
            throw NotReadable(shown, ex);
        }
        return build ?? throw NotReadable(shown, null);
    }

    private static BuildModel ToModel(Build build)
    {
        var targets = new List<TargetTiming>();
        var projects = new List<ProjectBuild>();
        var warnings = new List<WarningRecord>();
        var pending = new Stack<(BaseNode Node, string? ProjectFile)>();
        pending.Push((build, null));
        while (pending.Count > 0)
        {
            var (node, projectFile) = pending.Pop();
            switch (node)
            {
                case Project project:
                    projectFile = project.ProjectFile ?? string.Empty;
                    projects.Add(new ProjectBuild(projectFile, CopyProperties(project.GlobalProperties)));
                    break;
                case Target target:
                    targets.Add(new TargetTiming(
                        target.Name ?? string.Empty,
                        projectFile ?? string.Empty,
                        NonNegative(target.Duration),
                        NestedTargetTime(target)));
                    break;
                case Warning warning:
                    if (projectFile is not null)
                    {
                        warnings.Add(new WarningRecord(warning.Code ?? string.Empty, warning.Text ?? string.Empty, projectFile));
                    }
                    break;
            }
            if (node is TreeNode tree && tree.Children is { } children)
            {
                foreach (var child in children)
                {
                    pending.Push((child, projectFile));
                }
            }
        }
        return new BuildModel(targets, projects, warnings);
    }

    private static TimeSpan NestedTargetTime(Target target)
    {
        var total = TimeSpan.Zero;
        var pending = new Stack<BaseNode>();
        PushChildren(pending, target);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (node is Target nested)
            {
                total += NonNegative(nested.Duration);
                continue;
            }
            PushChildren(pending, node);
        }
        return total;
    }

    private static void PushChildren(Stack<BaseNode> stack, BaseNode node)
    {
        if (node is TreeNode tree && tree.Children is { } children)
        {
            foreach (var child in children)
            {
                stack.Push(child);
            }
        }
    }

    private static TimeSpan NonNegative(TimeSpan value)
    {
        return value < TimeSpan.Zero ? TimeSpan.Zero : value;
    }

    private static Dictionary<string, string> CopyProperties(IEnumerable<KeyValuePair<string, string>>? properties)
    {
        var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (properties is null)
        {
            return copy;
        }
        foreach (var pair in properties)
        {
            copy[pair.Key] = pair.Value ?? string.Empty;
        }
        return copy;
    }
}
