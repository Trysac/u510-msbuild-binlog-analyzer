using System.Globalization;
using FsCheck.Xunit;

namespace Trysac.MsbuildBinlogAnalyzer.Tests;

/// <summary>Property tests of the analysis against a simple, obviously correct version.</summary>
public sealed class AnalysisPropertiesTests
{
    private static BuildModel ModelOf(int[] millis)
    {
        var targets = millis.Select((ms, i) => new TargetTiming(
            "t" + (i % 7).ToString(CultureInfo.InvariantCulture),
            "p.proj",
            TimeSpan.FromMilliseconds(Math.Abs(ms % 1000))));
        return new BuildModel(targets, [], []);
    }

    [Property]
    public bool SlowTargetsMatchTheNaiveOrder(int[] millis)
    {
        var report = BinlogAnalyzer.Analyze(ModelOf(millis));
        var expected = millis
            .Select((ms, i) => (Name: "t" + (i % 7).ToString(CultureInfo.InvariantCulture), Ms: Math.Abs(ms % 1000)))
            .GroupBy(x => x.Name)
            .Select(g => (Name: g.Key, Ms: g.Sum(x => x.Ms)))
            .OrderByDescending(x => x.Ms)
            .ThenBy(x => x.Name, StringComparer.Ordinal)
            .Select(x => x.Name + ":" + x.Ms.ToString(CultureInfo.InvariantCulture));
        var actual = report.SlowTargets
            .Select(t => t.Name + ":" + ((int)t.OwnTime.TotalMilliseconds).ToString(CultureInfo.InvariantCulture));
        return expected.SequenceEqual(actual);
    }

    [Property]
    public bool TopNeverReturnsMoreThanRequested(int[] millis, byte top)
    {
        var limit = (top % 10) + 1;
        var all = BinlogAnalyzer.Analyze(ModelOf(millis)).SlowTargets;
        var limited = BinlogAnalyzer.Analyze(ModelOf(millis), new AnalyzerOptions { Top = limit }).SlowTargets;
        return limited.Count == Math.Min(limit, all.Count)
            && limited.Select(t => t.Name).SequenceEqual(all.Take(limit).Select(t => t.Name));
    }
}
