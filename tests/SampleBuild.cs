namespace Trysac.MsbuildBinlogAnalyzer.Tests;

/// <summary>A small fixture build made once per test run in a temporary folder outside the repository.</summary>
internal sealed class SampleBuild
{
    private static readonly Lazy<Task<SampleBuild>> Shared = new(CreateAsync);

    private static readonly (string Name, string Content)[] Files =
    [
        (
            "root.proj",
            """
            <Project DefaultTargets="Build">
              <Target Name="Build">
                <MSBuild Projects="a.proj;b.proj" Targets="Work" />
                <MSBuild Projects="lib.proj" Targets="Work" Properties="Flavor=A" />
                <MSBuild Projects="lib.proj" Targets="Work" Properties="Flavor=B" />
              </Target>
            </Project>
            """),
        (
            "a.proj",
            """
            <Project DefaultTargets="Work">
              <Target Name="Work">
                <Warning Code="CS0168" Text="The variable is declared but never used" />
              </Target>
            </Project>
            """),
        (
            "b.proj",
            """
            <Project DefaultTargets="Work">
              <Target Name="Work">
                <Warning Code="CS0168" Text="The variable is declared but never used" />
              </Target>
            </Project>
            """),
        (
            "lib.proj",
            """
            <Project DefaultTargets="Work">
              <Target Name="Step1"><Message Text="step 1" /></Target>
              <Target Name="Step2"><Message Text="step 2" /></Target>
              <Target Name="Step3"><Message Text="step 3" /></Target>
              <Target Name="Step4"><Message Text="step 4" /></Target>
              <Target Name="Step5"><Message Text="step 5" /></Target>
              <Target Name="Step6"><Message Text="step 6" /></Target>
              <Target Name="Work" DependsOnTargets="Step1;Step2;Step3;Step4;Step5;Step6">
                <Message Text="flavor $(Flavor)" Importance="high" />
              </Target>
            </Project>
            """),
        ("not-a-binlog.txt", "this is plain text, not a binary log"),
    ];

    private SampleBuild(string folder)
    {
        Folder = folder;
    }

    internal string Folder { get; }

    internal string BinlogPath => Path.Combine(Folder, "build.binlog");

    internal string NotABinlogPath => Path.Combine(Folder, "not-a-binlog.txt");

    internal static Task<SampleBuild> GetAsync()
    {
        return Shared.Value;
    }

    private static async Task<SampleBuild> CreateAsync()
    {
        var folder = Path.Combine(Path.GetTempPath(), "binlog-sample-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Cleanup(folder);
        foreach (var (name, content) in Files)
        {
            File.WriteAllText(Path.Combine(folder, name), content);
        }
        var result = await ProcessRunner.RunAsync(
            ProcessRunner.DotnetHost(),
            ["build", "root.proj", "-bl:build.binlog", "-nologo", "-nodeReuse:false"],
            folder);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException("sample build failed: " + result.Output + result.Error);
        }
        return new SampleBuild(folder);
    }

    private static void Cleanup(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup of a temporary folder.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup of a temporary folder.
        }
    }
}
