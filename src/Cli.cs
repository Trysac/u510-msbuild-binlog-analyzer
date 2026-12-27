using System.Globalization;

namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>The <c>binlog-analyzer</c> command line.</summary>
public static class Cli
{
    /// <summary>Success.</summary>
    public const int ExitOk = 0;

    /// <summary>The warning limit of <c>--max-warnings</c> was exceeded.</summary>
    public const int ExitLimitExceeded = 1;

    /// <summary>The input or the arguments are invalid.</summary>
    public const int ExitInput = 2;

    /// <summary>The number of slow targets printed when <c>--top</c> is not given.</summary>
    public const int DefaultTop = 10;

    private const int MaxShownArgument = 80;

    private const string UsageLine = "usage: binlog-analyzer <file.binlog> [--format text|json] [--top N] [--max-warnings N]";

    private const string Help = UsageLine + "\n"
        + "\n"
        + "  --format text|json  output format (default text)\n"
        + "  --top N             show at most N slow targets (default 10)\n"
        + "  --max-warnings N    exit with code 1 when there are more than N warning groups\n"
        + "\n"
        + "exit codes: 0 success, 1 warning limit exceeded, 2 input or usage error\n";

    /// <summary>Runs the command.</summary>
    /// <param name="args">The command-line arguments, without the program name.</param>
    /// <param name="stdout">Receives the report.</param>
    /// <param name="stderr">Receives error messages.</param>
    /// <returns>The exit code: 0, 1 when the warning limit is exceeded, 2 for input or usage errors.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static int Run(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);
        var parsed = Parse(args);
        if (parsed.Error is not null)
        {
            stderr.Write(parsed.Error + "\n" + UsageLine + "\n");
            return ExitInput;
        }
        if (parsed.ShowHelp)
        {
            stdout.Write(Help);
            return ExitOk;
        }
        BuildReport report;
        try
        {
            report = BinlogAnalyzer.Analyze(parsed.Path, new AnalyzerOptions { Top = parsed.Top });
        }
        catch (BinlogAnalyzerException ex)
        {
            stderr.Write(ex.Message + "\n");
            return ExitInput;
        }
        stdout.Write(parsed.Json ? ReportFormatter.ToJson(report) + "\n" : ReportFormatter.ToText(report));
        if (parsed.MaxWarnings is { } limit && report.Warnings.Count > limit)
        {
            var found = report.Warnings.Count.ToString(CultureInfo.InvariantCulture);
            var allowed = limit.ToString(CultureInfo.InvariantCulture);
            stderr.Write($"too many warning groups: {found} found, but --max-warnings {allowed} allows at most {allowed}\n");
            return ExitLimitExceeded;
        }
        return ExitOk;
    }

    private static ParsedArgs Parse(IReadOnlyList<string> args)
    {
        var path = string.Empty;
        var json = false;
        var top = DefaultTop;
        int? maxWarnings = null;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new ParsedArgs { ShowHelp = true };
                case "--format":
                    i++;
                    var format = i < args.Count ? args[i] : null;
                    if (format == "json")
                    {
                        json = true;
                    }
                    else if (format == "text")
                    {
                        json = false;
                    }
                    else
                    {
                        return Fail("--format needs text or json");
                    }
                    break;
                case "--top":
                    i++;
                    if (!TryNumber(args, i, 1, out top))
                    {
                        return Fail("--top needs a whole number of at least 1");
                    }
                    break;
                case "--max-warnings":
                    i++;
                    if (!TryNumber(args, i, 0, out var limit))
                    {
                        return Fail("--max-warnings needs a whole number of at least 0");
                    }
                    maxWarnings = limit;
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        return Fail("unknown option: " + BinlogAnalyzerException.Shorten(arg, MaxShownArgument));
                    }
                    if (path.Length > 0)
                    {
                        return Fail("unexpected argument: " + BinlogAnalyzerException.Shorten(arg, MaxShownArgument));
                    }
                    path = arg;
                    break;
            }
        }
        if (path.Length == 0)
        {
            return Fail("missing binlog file");
        }
        return new ParsedArgs { Path = path, Json = json, Top = top, MaxWarnings = maxWarnings };
    }

    private static ParsedArgs Fail(string error)
    {
        return new ParsedArgs { Error = error };
    }

    private static bool TryNumber(IReadOnlyList<string> args, int index, int minimum, out int value)
    {
        value = 0;
        return index < args.Count
            && int.TryParse(args[index], NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value >= minimum;
    }

    private sealed record ParsedArgs
    {
        public string Path { get; init; } = string.Empty;

        public bool Json { get; init; }

        public int Top { get; init; } = DefaultTop;

        public int? MaxWarnings { get; init; }

        public bool ShowHelp { get; init; }

        public string? Error { get; init; }
    }
}
