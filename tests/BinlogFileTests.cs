using Xunit;

namespace Trysac.MsbuildBinlogAnalyzer.Tests;

/// <summary>Tests that read a binary log made with dotnet build on a small fixture.</summary>
public sealed class BinlogFileTests
{
    [Fact(DisplayName = "dotnet build -bl")]
    public async Task AnalyzeReadsABinlogMadeWithDotnetBuild()
    {
        var sample = await SampleBuild.GetAsync();
        var report = BinlogAnalyzer.Analyze(sample.BinlogPath);
        var work = Assert.Single(report.SlowTargets, t => t.Name == "Work");
        Assert.Equal(4, work.Executions);
        Assert.All(report.SlowTargets, t => Assert.True(t.OwnTime <= t.TotalTime));
    }

    [Fact]
    public async Task SlowTargetsAreOrderedByOwnTimeThenName()
    {
        var sample = await SampleBuild.GetAsync();
        var targets = BinlogAnalyzer.Analyze(sample.BinlogPath).SlowTargets;
        Assert.True(targets.Count >= 5);
        for (var i = 1; i < targets.Count; i++)
        {
            var before = targets[i - 1];
            var after = targets[i];
            Assert.True(
                before.OwnTime > after.OwnTime
                || (before.OwnTime == after.OwnTime && string.CompareOrdinal(before.Name, after.Name) < 0));
        }
    }

    [Fact]
    public async Task TopLimitsTheSlowTargetsOfARealLog()
    {
        var sample = await SampleBuild.GetAsync();
        var report = BinlogAnalyzer.Analyze(sample.BinlogPath, new AnalyzerOptions { Top = 3 });
        Assert.Equal(3, report.SlowTargets.Count);
    }

    [Fact]
    public async Task AProjectBuiltWithTwoSetsOfPropertiesIsRepeated()
    {
        var sample = await SampleBuild.GetAsync();
        var report = BinlogAnalyzer.Analyze(sample.BinlogPath);
        var repeated = Assert.Single(report.RepeatedBuilds, r => r.Project.EndsWith("lib.proj", StringComparison.Ordinal));
        Assert.Equal(2, repeated.PropertySets.Count);
        var difference = Assert.Single(repeated.Differences);
        Assert.Equal("Flavor", difference.Name);
        Assert.Equal("A,B", string.Join(',', difference.Values));
        Assert.DoesNotContain(report.RepeatedBuilds, r => Path.GetFileName(r.Project) == "a.proj");
        Assert.DoesNotContain(report.RepeatedBuilds, r => Path.GetFileName(r.Project) == "b.proj");
    }

    [Fact]
    public async Task TheSameWarningFromTwoProjectsIsOneGroupInARealLog()
    {
        var sample = await SampleBuild.GetAsync();
        var group = Assert.Single(BinlogAnalyzer.Analyze(sample.BinlogPath).Warnings);
        Assert.Equal("CS0168", group.Code);
        Assert.Equal(2, group.Count);
        Assert.Equal("a.proj,b.proj", string.Join(',', group.Projects));
        Assert.Contains("declared but never used", group.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadModelListsTheProjectBuilds()
    {
        var sample = await SampleBuild.GetAsync();
        var model = BinlogAnalyzer.ReadModel(sample.BinlogPath);
        var lib = model.Projects.Where(p => p.ProjectFile.EndsWith("lib.proj", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, lib.Count);
        Assert.All(lib, p => Assert.False(p.IsRestore));
    }

    [Fact]
    public void AMissingFileIsAnInputError()
    {
        var error = Assert.Throws<BinlogAnalyzerException>(() => BinlogAnalyzer.Analyze("missing.binlog"));
        Assert.Equal(ErrorCodes.FileNotFound, error.Code);
        Assert.Equal("file not found: missing.binlog", error.Message);
    }

    [Fact]
    public async Task AFolderIsAnInputError()
    {
        var sample = await SampleBuild.GetAsync();
        var error = Assert.Throws<BinlogAnalyzerException>(() => BinlogAnalyzer.Analyze(sample.Folder));
        Assert.Equal(ErrorCodes.IsDirectory, error.Code);
    }

    [Fact]
    public async Task APlainTextFileIsNotABinaryLog()
    {
        var sample = await SampleBuild.GetAsync();
        var error = Assert.Throws<BinlogAnalyzerException>(() => BinlogAnalyzer.Analyze(sample.NotABinlogPath));
        Assert.Equal(ErrorCodes.NotBinaryLog, error.Code);
        Assert.Contains("not a readable binary log", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileLargerThanTheLimitIsRejected()
    {
        var sample = await SampleBuild.GetAsync();
        var error = Assert.Throws<BinlogAnalyzerException>(
            () => BinlogAnalyzer.Analyze(sample.BinlogPath, new AnalyzerOptions { MaxFileBytes = 4 }));
        Assert.Equal(ErrorCodes.FileTooLarge, error.Code);
    }
}
