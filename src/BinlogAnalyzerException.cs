namespace Trysac.MsbuildBinlogAnalyzer;

/// <summary>
/// Base error of this library. <see cref="Code"/> is a stable machine-readable value from
/// <see cref="ErrorCodes"/>; messages never exceed 200 characters.
/// </summary>
public sealed class BinlogAnalyzerException : Exception
{
    private const int MaxMessageLength = 200;
    private const string GenericCode = "error";

    /// <summary>Initializes a generic error.</summary>
    public BinlogAnalyzerException()
        : this(GenericCode, "binary log analysis failed", null)
    {
    }

    /// <summary>Initializes a generic error with a message.</summary>
    /// <param name="message">The message, shortened to 200 characters.</param>
    public BinlogAnalyzerException(string message)
        : this(GenericCode, message, null)
    {
    }

    /// <summary>Initializes a generic error with a message and a cause.</summary>
    /// <param name="message">The message, shortened to 200 characters.</param>
    /// <param name="innerException">The cause.</param>
    public BinlogAnalyzerException(string message, Exception innerException)
        : this(GenericCode, message, innerException)
    {
    }

    private BinlogAnalyzerException(string code, string message, Exception? inner)
        : base(Shorten(message, MaxMessageLength), inner)
    {
        Code = code;
    }

    /// <summary>Gets the stable machine-readable error code, see <see cref="ErrorCodes"/>.</summary>
    public string Code { get; }

    internal static BinlogAnalyzerException Create(string code, string message, Exception? inner = null)
    {
        return new BinlogAnalyzerException(code, message, inner);
    }

    internal static string Shorten(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }
        return text[..(maxLength - 3)] + "...";
    }
}
