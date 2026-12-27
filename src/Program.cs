namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>Entry point, used when the project is built as an executable.</summary>
internal static class Program
{
    internal static int Main(string[] args)
    {
        return Cli.Run(args, Console.Out, Console.Error);
    }
}
