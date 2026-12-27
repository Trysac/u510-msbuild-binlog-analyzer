namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>Options of <see cref="BinlogAnalyzer"/>.</summary>
public sealed record AnalyzerOptions
{
    /// <summary>Gets the maximum number of slow targets in the report; null keeps all of them.</summary>
    public int? Top { get; init; }

    /// <summary>Gets the largest accepted binary log in bytes.</summary>
    public long MaxFileBytes { get; init; } = BinlogAnalyzer.DefaultMaxFileBytes;
}
