using System.Runtime.CompilerServices;
using Xunit;

namespace Trysac.MsbuildBinlogAnalyzer.Tests;

/// <summary>Builds the command as an executable and starts it as a separate process.</summary>
public sealed class CliProcessTests
{
    private static string RepoRoot([CallerFilePath] string? thisFile = null)
    {
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, ".."));
    }

    [Fact]
    public async Task TheBuiltCommandRunsAsASeparateProcess()
    {
        var sample = await SampleBuild.GetAsync();
        var output = Path.Combine(Path.GetTempPath(), "binlog-cli-" + Guid.NewGuid().ToString("N"));
        try
        {
            var host = ProcessRunner.DotnetHost();
            var root = RepoRoot();
            var build = await ProcessRunner.RunAsync(
                host,
                ["build", Path.Combine(root, "src"), "-c", "Cli", "-p:OutputType=Exe", "-p:UseAppHost=false", "-o", output],
                root);
            Assert.True(build.ExitCode == 0, build.Output + build.Error);
            var dll = Path.Combine(output, "Trysac.MsbuildBinlogAnalyzer.dll");

            var json = await ProcessRunner.RunAsync(host, [dll, "build.binlog", "--format", "json"], sample.Folder);
            Assert.Equal(0, json.ExitCode);
            Assert.Contains("\"slowTargets\"", json.Output, StringComparison.Ordinal);
            Assert.Contains("\"repeatedBuilds\"", json.Output, StringComparison.Ordinal);
            Assert.Contains("\"warnings\"", json.Output, StringComparison.Ordinal);

            var limit = await ProcessRunner.RunAsync(host, [dll, "build.binlog", "--max-warnings", "0"], sample.Folder);
            Assert.Equal(1, limit.ExitCode);
            Assert.Contains("Slow targets", limit.Output, StringComparison.Ordinal);
            Assert.Contains("--max-warnings 0", limit.Error, StringComparison.Ordinal);

            var missing = await ProcessRunner.RunAsync(host, [dll, "missing.binlog"], sample.Folder);
            Assert.Equal(2, missing.ExitCode);
            Assert.Contains("file not found: missing.binlog", missing.Error, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(output))
            {
                Directory.Delete(output, recursive: true);
            }
        }
    }
}
