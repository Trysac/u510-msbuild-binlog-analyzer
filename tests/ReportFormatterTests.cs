using System.Text.Json;
using Xunit;

namespace Trysac.MsbuildBinlogAnalyzer.Tests;

/// <summary>Tests of the text and JSON rendering.</summary>
public sealed class ReportFormatterTests
{
    private static BuildReport Sample()
    {
        var debug = new Dictionary<string, string> { ["Flavor"] = "A", ["Platform"] = "x64" };
        var release = new Dictionary<string, string> { ["Platform"] = "x64" };
        return new BuildReport(
            [new SlowTarget("Compile", TimeSpan.FromMilliseconds(30), TimeSpan.FromMilliseconds(35), 2)],
            [new RepeatedBuild("lib.proj", 2, [debug, release], [new PropertyDifference("Flavor", ["A", null])])],
            [new WarningGroup("CS0168", "unused\nvariable", 2, ["a.proj", "b.proj"])]);
    }

    [Fact]
    public void TextHasTheThreeSections()
    {
        var text = ReportFormatter.ToText(Sample());
        var lines = text.Split('\n');
        Assert.Contains("Slow targets", lines);
        Assert.Contains("Repeated builds", lines);
        Assert.Contains("Warnings", lines);
        Assert.Contains("30.0 ms  Compile  (runs 2, total 35.0 ms)", text, StringComparison.Ordinal);
        Assert.Contains("lib.proj: 2 builds, 2 property sets", text, StringComparison.Ordinal);
        Assert.Contains("set 1: Flavor=A; Platform=x64", text, StringComparison.Ordinal);
        Assert.Contains("differs: Flavor = A | (unset)", text, StringComparison.Ordinal);
        Assert.Contains("CS0168 x2 [a.proj, b.proj]: unused variable", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyReportShowsNoneInEverySection()
    {
        var text = ReportFormatter.ToText(new BuildReport([], [], []));
        Assert.Equal("Slow targets\n  (none)\n\nRepeated builds\n  (none)\n\nWarnings\n  (none)\n", text);
    }

    [Fact]
    public void EmptyAndCodelessItemsHaveReadableText()
    {
        var report = new BuildReport(
            [],
            [new RepeatedBuild("p.proj", 2, [new Dictionary<string, string>(), new Dictionary<string, string>()], [])],
            [new WarningGroup(string.Empty, "no code here", 1, [])]);
        var text = ReportFormatter.ToText(report);
        Assert.Contains("set 1: (no global properties)", text, StringComparison.Ordinal);
        Assert.Contains("(no code) x1 []: no code here", text, StringComparison.Ordinal);
    }

    [Fact]
    public void JsonHasTheThreeKeys()
    {
        using var document = JsonDocument.Parse(ReportFormatter.ToJson(Sample()));
        var root = document.RootElement;
        var target = root.GetProperty("slowTargets")[0];
        Assert.Equal("Compile", target.GetProperty("name").GetString());
        Assert.Equal(2, target.GetProperty("executions").GetInt32());
        Assert.Equal(30, target.GetProperty("ownMs").GetDouble());
        Assert.Equal(35, target.GetProperty("totalMs").GetDouble());
        var repeated = root.GetProperty("repeatedBuilds")[0];
        Assert.Equal("lib.proj", repeated.GetProperty("project").GetString());
        Assert.Equal(2, repeated.GetProperty("propertySets").GetArrayLength());
        var values = repeated.GetProperty("differences")[0].GetProperty("values");
        Assert.Equal("A", values[0].GetString());
        Assert.Equal(JsonValueKind.Null, values[1].ValueKind);
        var warning = root.GetProperty("warnings")[0];
        Assert.Equal("CS0168", warning.GetProperty("code").GetString());
        Assert.Equal(2, warning.GetProperty("count").GetInt32());
        Assert.Equal(2, warning.GetProperty("projects").GetArrayLength());
    }

    [Fact]
    public void AnEmptyReportGivesEmptyJsonArrays()
    {
        Assert.Equal(
            "{\"slowTargets\":[],\"repeatedBuilds\":[],\"warnings\":[]}",
            ReportFormatter.ToJson(new BuildReport([], [], [])));
    }

    [Fact]
    public void NullReportsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => ReportFormatter.ToText(null!));
        Assert.Throws<ArgumentNullException>(() => ReportFormatter.ToJson(null!));
    }
}
