using System.Globalization;
using System.Text.Json;
using Xunit;

namespace Trysac.MsbuildBinlogAnalyzer.Tests;

/// <summary>Tests of the command line, called in process.</summary>
public sealed class CliTests
{
    private static CliResult RunArgs(IReadOnlyList<string> args)
    {
        using var stdout = new StringWriter(CultureInfo.InvariantCulture);
        using var stderr = new StringWriter(CultureInfo.InvariantCulture);
        var exit = Cli.Run(args, stdout, stderr);
        return new CliResult(exit, stdout.ToString(), stderr.ToString());
    }

    private static CliResult Run(string path, string options)
    {
        var args = new List<string> { path };
        args.AddRange(options.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return RunArgs(args);
    }

    [Fact]
    public async Task TextOutputHasTheThreeSections()
    {
        var sample = await SampleBuild.GetAsync();
        var result = Run(sample.BinlogPath, string.Empty);
        Assert.Equal(0, result.Exit);
        Assert.Equal(string.Empty, result.Err);
        var lines = result.Out.Split('\n');
        Assert.Contains("Slow targets", lines);
        Assert.Contains("Repeated builds", lines);
        Assert.Contains("Warnings", lines);
        Assert.Contains("CS0168 x2 [a.proj, b.proj]", result.Out, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "binlog-analyzer build.binlog")]
    public async Task TheDocumentedCommandLineWorks()
    {
        var sample = await SampleBuild.GetAsync();
        var line = "binlog-analyzer build.binlog".Split(' ');
        var result = RunArgs([Path.Combine(sample.Folder, line[1])]);
        Assert.Equal(0, result.Exit);
        Assert.Contains("Slow targets", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public async Task JsonOutputHasTheThreeKeys()
    {
        var sample = await SampleBuild.GetAsync();
        var result = Run(sample.BinlogPath, "--format json");
        Assert.Equal(0, result.Exit);
        using var document = JsonDocument.Parse(result.Out);
        var root = document.RootElement;
        Assert.True(root.TryGetProperty("slowTargets", out _));
        Assert.True(root.TryGetProperty("repeatedBuilds", out _));
        Assert.True(root.TryGetProperty("warnings", out _));
    }

    [Fact]
    public async Task TextFormatCanBeRequestedExplicitly()
    {
        var sample = await SampleBuild.GetAsync();
        var result = Run(sample.BinlogPath, "--format text");
        Assert.Equal(0, result.Exit);
        Assert.Contains("Slow targets", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TopLimitsTheSlowTargets()
    {
        var sample = await SampleBuild.GetAsync();
        var result = Run(sample.BinlogPath, "--format json --top 5");
        Assert.Equal(0, result.Exit);
        using var document = JsonDocument.Parse(result.Out);
        Assert.Equal(5, document.RootElement.GetProperty("slowTargets").GetArrayLength());
    }

    [Fact]
    public async Task MaxWarningsZeroFailsWhenThereIsAWarningGroup()
    {
        var sample = await SampleBuild.GetAsync();
        var result = Run(sample.BinlogPath, "--max-warnings 0");
        Assert.Equal(1, result.Exit);
        Assert.Contains("--max-warnings 0", result.Err, StringComparison.Ordinal);
        Assert.Contains("Warnings", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MaxWarningsAtOrAboveTheCountPasses()
    {
        var sample = await SampleBuild.GetAsync();
        var count = BinlogAnalyzer.Analyze(sample.BinlogPath).Warnings.Count;
        var result = Run(sample.BinlogPath, "--max-warnings " + count.ToString(CultureInfo.InvariantCulture));
        Assert.Equal(0, result.Exit);
        Assert.Equal(string.Empty, result.Err);
    }

    [Fact]
    public void AMissingFileEndsWithExitCodeTwo()
    {
        var result = Run("missing.binlog", string.Empty);
        Assert.Equal(2, result.Exit);
        Assert.Contains("file not found: missing.binlog", result.Err, StringComparison.Ordinal);
        Assert.Equal(string.Empty, result.Out);
    }

    [Fact]
    public async Task AFileThatIsNotABinaryLogEndsWithExitCodeTwo()
    {
        var sample = await SampleBuild.GetAsync();
        var result = Run(sample.NotABinlogPath, string.Empty);
        Assert.Equal(2, result.Exit);
        Assert.Contains("not a readable binary log", result.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFolderGivenAsFileEndsWithExitCodeTwo()
    {
        var sample = await SampleBuild.GetAsync();
        var result = Run(sample.Folder, string.Empty);
        Assert.Equal(2, result.Exit);
        Assert.Contains("is a directory", result.Err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("--bogus")]
    [InlineData("--top 5")]
    [InlineData("x.binlog --format")]
    [InlineData("x.binlog --format xml")]
    [InlineData("x.binlog --top")]
    [InlineData("x.binlog --top 0")]
    [InlineData("x.binlog --top abc")]
    [InlineData("x.binlog --top -1")]
    [InlineData("x.binlog --top 99999999999")]
    [InlineData("x.binlog --max-warnings")]
    [InlineData("x.binlog --max-warnings -1")]
    [InlineData("x.binlog y.binlog")]
    public void UsageErrorsEndWithExitCodeTwo(string line)
    {
        var result = RunArgs(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(2, result.Exit);
        Assert.Contains("usage: binlog-analyzer", result.Err, StringComparison.Ordinal);
        Assert.Equal(string.Empty, result.Out);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public void HelpPrintsTheUsage(string flag)
    {
        var result = RunArgs([flag]);
        Assert.Equal(0, result.Exit);
        Assert.Contains("usage: binlog-analyzer", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Throws<ArgumentNullException>(() => Cli.Run(null!, writer, writer));
        Assert.Throws<ArgumentNullException>(() => Cli.Run([], null!, writer));
        Assert.Throws<ArgumentNullException>(() => Cli.Run([], writer, null!));
    }

    private sealed record CliResult(int Exit, string Out, string Err);
}
