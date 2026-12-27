using Xunit;

namespace Trysac.MsbuildBinlogAnalyzer.Tests;

/// <summary>Tests of the analysis of hand-made build models.</summary>
public sealed class BuildModelAnalysisTests
{
    private static TargetTiming Target(string name, int ms, int childMs = 0)
    {
        return new TargetTiming(name, "a.proj", TimeSpan.FromMilliseconds(ms), TimeSpan.FromMilliseconds(childMs));
    }

    private static ProjectBuild Build(string file, params (string Key, string Value)[] properties)
    {
        return new ProjectBuild(file, properties.ToDictionary(p => p.Key, p => p.Value));
    }

    private static WarningRecord Warn(string code, string message, string project)
    {
        return new WarningRecord(code, message, project);
    }

    private static BuildModel TargetsOnly(params TargetTiming[] targets)
    {
        return new BuildModel(targets, [], []);
    }

    [Fact(DisplayName = "a build model gives the exact order")]
    public void ABuildModelGivesTheExactOrder()
    {
        var model = TargetsOnly(Target("Link", 10), Target("Compile", 30), Target("Pack", 20));
        var report = BinlogAnalyzer.Analyze(model);
        Assert.Equal("Compile,Pack,Link", string.Join(',', report.SlowTargets.Select(t => t.Name)));
        Assert.Equal("30,20,10", string.Join(',', report.SlowTargets.Select(t => (int)t.OwnTime.TotalMilliseconds)));
    }

    [Fact]
    public void TiesAreOrderedByName()
    {
        var report = BinlogAnalyzer.Analyze(TargetsOnly(Target("B", 10), Target("C", 10), Target("A", 10)));
        Assert.Equal("A,B,C", string.Join(',', report.SlowTargets.Select(t => t.Name)));
    }

    [Fact]
    public void ChildTargetsAreSubtractedFromTheOwnTime()
    {
        var report = BinlogAnalyzer.Analyze(TargetsOnly(Target("Outer", 50, 40), Target("Inner", 30)));
        Assert.Equal("Inner,Outer", string.Join(',', report.SlowTargets.Select(t => t.Name)));
        var outer = Assert.Single(report.SlowTargets, t => t.Name == "Outer");
        Assert.Equal(10, (int)outer.OwnTime.TotalMilliseconds);
        Assert.Equal(50, (int)outer.TotalTime.TotalMilliseconds);
    }

    [Fact]
    public void OwnTimeNeverGoesNegative()
    {
        var report = BinlogAnalyzer.Analyze(TargetsOnly(Target("X", 10, 30)));
        Assert.Equal(TimeSpan.Zero, Assert.Single(report.SlowTargets).OwnTime);
    }

    [Fact]
    public void ExecutionsOfTheSameTargetAreSummed()
    {
        var report = BinlogAnalyzer.Analyze(TargetsOnly(Target("Compile", 30), Target("Compile", 20)));
        var compile = Assert.Single(report.SlowTargets);
        Assert.Equal(50, (int)compile.OwnTime.TotalMilliseconds);
        Assert.Equal(2, compile.Executions);
    }

    [Fact]
    public void TopLimitsTheSlowTargets()
    {
        var model = TargetsOnly(
            Target("T1", 10),
            Target("T2", 20),
            Target("T3", 30),
            Target("T4", 40),
            Target("T5", 50),
            Target("T6", 60),
            Target("T7", 70));
        var report = BinlogAnalyzer.Analyze(model, new AnalyzerOptions { Top = 5 });
        Assert.Equal("T7,T6,T5,T4,T3", string.Join(',', report.SlowTargets.Select(t => t.Name)));
        Assert.Equal(7, BinlogAnalyzer.Analyze(model).SlowTargets.Count);
    }

    [Fact]
    public void RepeatedBuildsListBothSetsAndTheDifference()
    {
        var model = new BuildModel(
            [],
            [
                Build("lib.proj", ("Configuration", "Debug"), ("Platform", "x64")),
                Build("lib.proj", ("Configuration", "Release"), ("Platform", "x64")),
            ],
            []);
        var repeated = Assert.Single(BinlogAnalyzer.Analyze(model).RepeatedBuilds);
        Assert.Equal("lib.proj", repeated.Project);
        Assert.Equal(2, repeated.Builds);
        Assert.Equal(2, repeated.PropertySets.Count);
        var difference = Assert.Single(repeated.Differences);
        Assert.Equal("Configuration", difference.Name);
        Assert.Equal("Debug,Release", string.Join(',', difference.Values));
    }

    [Fact]
    public void ASetMissingAPropertyShowsNullInTheDifference()
    {
        var model = new BuildModel(
            [],
            [Build("lib.proj", ("A", "1"), ("B", "2")), Build("lib.proj", ("A", "1"))],
            []);
        var repeated = Assert.Single(BinlogAnalyzer.Analyze(model).RepeatedBuilds);
        var difference = Assert.Single(repeated.Differences);
        Assert.Equal("B", difference.Name);
        Assert.Equal(",2", string.Join(',', difference.Values));
    }

    [Fact]
    public void TheSameSetTwiceIsNotRepeated()
    {
        var model = new BuildModel([], [Build("lib.proj", ("A", "1")), Build("lib.proj", ("a", "1"))], []);
        Assert.Empty(BinlogAnalyzer.Analyze(model).RepeatedBuilds);
    }

    [Fact]
    public void RestoreRunsDoNotCount()
    {
        var model = new BuildModel(
            [],
            [
                Build("app.csproj", ("MSBuildRestoreSessionId", "abc"), ("Configuration", "Debug")),
                Build("app.csproj", ("Configuration", "Debug")),
                Build("lib.csproj", ("MSBuildRestoreSessionId", "abc"), ("X", "1")),
                Build("lib.csproj", ("MSBuildRestoreSessionId", "def"), ("X", "2")),
            ],
            []);
        Assert.Empty(BinlogAnalyzer.Analyze(model).RepeatedBuilds);
    }

    [Fact]
    public void RepeatedBuildsAreOrderedByProject()
    {
        var model = new BuildModel(
            [],
            [
                Build("z.proj", ("A", "1")),
                Build("z.proj", ("A", "2")),
                Build("b.proj", ("A", "1")),
                Build("b.proj", ("A", "2")),
                Build("b.proj", ("A", "3")),
            ],
            []);
        var report = BinlogAnalyzer.Analyze(model);
        Assert.Equal("b.proj,z.proj", string.Join(',', report.RepeatedBuilds.Select(r => r.Project)));
        Assert.Equal(3, report.RepeatedBuilds[0].PropertySets.Count);
    }

    [Fact]
    public void TheSameWarningFromTwoProjectsIsOneGroup()
    {
        var model = new BuildModel(
            [],
            [],
            [
                Warn("CS0168", "unused variable", "/src/b.proj"),
                Warn("CS0168", "unused variable", "C:\\src\\a.proj"),
            ]);
        var group = Assert.Single(BinlogAnalyzer.Analyze(model).Warnings);
        Assert.Equal("CS0168", group.Code);
        Assert.Equal("unused variable", group.Message);
        Assert.Equal(2, group.Count);
        Assert.Equal("a.proj,b.proj", string.Join(',', group.Projects));
    }

    [Fact]
    public void WarningsDifferByCodeAndMessage()
    {
        var model = new BuildModel(
            [],
            [],
            [
                Warn("CS0168", "one", "a.proj"),
                Warn("CS0168", "two", "a.proj"),
                Warn("CS0169", "one", "a.proj"),
                Warn("CS0169", "one", "a.proj"),
                Warn("CS0169", "one", ""),
            ]);
        var warnings = BinlogAnalyzer.Analyze(model).Warnings;
        Assert.Equal(3, warnings.Count);
        Assert.Equal("CS0169", warnings[0].Code);
        Assert.Equal(3, warnings[0].Count);
        Assert.Equal("a.proj", Assert.Single(warnings[0].Projects));
        Assert.Equal("one,two", string.Join(',', warnings.Skip(1).Select(w => w.Message)));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => BinlogAnalyzer.Analyze((BuildModel)null!));
        Assert.Throws<ArgumentNullException>(() => BinlogAnalyzer.Analyze((string)null!));
        Assert.Throws<ArgumentNullException>(() => BinlogAnalyzer.ReadModel(null!));
        Assert.ThrowsAny<ArgumentException>(() => new BuildModel(null!, [], []));
        Assert.ThrowsAny<ArgumentException>(() => new BuildModel([], null!, []));
        Assert.ThrowsAny<ArgumentException>(() => new BuildModel([], [], null!));
        Assert.ThrowsAny<ArgumentException>(() => new BuildModel([null!], [], []));
    }

    [Fact]
    public void EntriesWithNullFieldsAreRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => new BuildModel([new TargetTiming(null!, "p", TimeSpan.Zero)], [], []));
        Assert.ThrowsAny<ArgumentException>(() => new BuildModel([], [new ProjectBuild("p", null!)], []));
        Assert.ThrowsAny<ArgumentException>(() => new BuildModel([], [], [new WarningRecord(null!, "m", "p")]));
    }

    [Fact]
    public void ATooLargeModelIsRejected()
    {
        var many = Enumerable.Repeat(Target("X", 1), BuildModel.MaxEntries + 1);
        var error = Assert.Throws<BinlogAnalyzerException>(() => new BuildModel(many, [], []));
        Assert.Equal(ErrorCodes.ModelTooLarge, error.Code);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(-3, 100)]
    [InlineData(1, 0)]
    public void InvalidOptionsAreRejected(int top, long maxBytes)
    {
        var options = new AnalyzerOptions { Top = top, MaxFileBytes = maxBytes };
        var error = Assert.Throws<BinlogAnalyzerException>(() => BinlogAnalyzer.Analyze(TargetsOnly(), options));
        Assert.Equal(ErrorCodes.InvalidOption, error.Code);
    }

    [Fact]
    public void TheExceptionKeepsItsCodeMessageAndCause()
    {
        var cause = new InvalidOperationException("cause");
        Assert.Equal("error", new BinlogAnalyzerException().Code);
        Assert.Equal("custom", new BinlogAnalyzerException("custom").Message);
        Assert.Same(cause, new BinlogAnalyzerException("custom", cause).InnerException);
        Assert.Equal(200, new BinlogAnalyzerException(new string('x', 500)).Message.Length);
    }
}
