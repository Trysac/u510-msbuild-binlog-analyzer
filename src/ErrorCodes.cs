namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>Stable machine-readable values of <see cref="BinlogAnalyzerException.Code"/>.</summary>
public static class ErrorCodes
{
    /// <summary>The file does not exist.</summary>
    public const string FileNotFound = "file_not_found";

    /// <summary>A folder was given where a file is expected.</summary>
    public const string IsDirectory = "is_directory";

    /// <summary>The file is not a readable MSBuild binary log.</summary>
    public const string NotBinaryLog = "not_a_binlog";

    /// <summary>The file is larger than the configured size limit.</summary>
    public const string FileTooLarge = "file_too_large";

    /// <summary>The file exists but cannot be opened or read.</summary>
    public const string Unreadable = "file_unreadable";

    /// <summary>An analyzer option has an invalid value.</summary>
    public const string InvalidOption = "invalid_option";

    /// <summary>A build model holds more entries than the limit allows.</summary>
    public const string ModelTooLarge = "model_too_large";
}
