namespace ZXmachina.Formats;

/// <summary>Why a format could not be read or written.</summary>
public enum FormatErrorKind
{
    /// <summary>Input ended before a complete structure was read.</summary>
    Truncated,

    /// <summary>A field has a value the format does not allow.</summary>
    Invalid,

    /// <summary>Valid, but not supported (yet).</summary>
    Unsupported,
}

/// <summary>
/// Typed error for all format parsing and writing. Parsers throw this (and only this) for bad input;
/// they never let IndexOutOfRange, OverflowException or similar escape.
/// </summary>
public sealed class ZxFormatException : Exception
{
    public ZxFormatException(FormatErrorKind kind, string what)
        : base($"{kind}: {what}")
    {
        Kind = kind;
        What = what;
    }

    public FormatErrorKind Kind { get; }

    /// <summary>Short description of the field or structure involved.</summary>
    public string What { get; }
}
