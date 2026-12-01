namespace NetEvolve.Schemas.Xml.Contracts;

using System;

/// <summary>A fatal error found while reading: the table row and the position.</summary>
public sealed class XmlDiagnostic
{
    /// <summary>Initializes a new instance of the <see cref="XmlDiagnostic"/> class.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="position">The position where the error was found.</param>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> is <see langword="null"/>.</exception>
    public XmlDiagnostic(XmlErrorCode code, XmlPosition position)
    {
        ArgumentNullException.ThrowIfNull(code);
        Code = code;
        Position = position;
    }

    /// <summary>Initializes a new instance of the <see cref="XmlDiagnostic"/> class for an error found in byte input.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="position">The position where the error was found.</param>
    /// <param name="byteOffset">The zero-based offset of the first byte of the offending character in the raw input, or <see langword="null"/> when it is not known.</param>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> is <see langword="null"/>.</exception>
    public XmlDiagnostic(XmlErrorCode code, XmlPosition position, long? byteOffset)
        : this(code, position) => ByteOffset = byteOffset;

    /// <summary>Initializes a new instance of the <see cref="XmlDiagnostic"/> class for an error found inside the replacement text of an entity.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="position">The position where the error was found.</param>
    /// <param name="entityDepth">The number of open entity frames; zero for input outside entity replacement text.</param>
    /// <param name="innermostEntityName">The name of the innermost open entity, or <see langword="null"/> when there is none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> is <see langword="null"/>.</exception>
    public XmlDiagnostic(XmlErrorCode code, XmlPosition position, int entityDepth, string? innermostEntityName)
        : this(code, position)
    {
        EntityDepth = entityDepth;
        InnermostEntityName = innermostEntityName;
    }

    /// <summary>Gets the error code.</summary>
    public XmlErrorCode Code { get; }

    /// <summary>Gets the position where the error was found.</summary>
    public XmlPosition Position { get; }

    /// <summary>
    /// Gets the zero-based offset of the first byte of the offending character in the raw input, counted from the first input byte
    /// (a leading byte order mark counts, unlike <see cref="XmlPosition.CharOffset"/>); <see langword="null"/> for character input, inside
    /// entity replacement text, and where the offset is not known.
    /// </summary>
    public long? ByteOffset { get; }

    /// <summary>
    /// Gets the number of entity frames that were open where the error was found: zero for input outside entity
    /// replacement text, one inside the replacement text of a referenced entity, two inside an entity that it references.
    /// </summary>
    public int EntityDepth { get; }

    /// <summary>Gets the name of the innermost open entity, or <see langword="null"/> when the error is outside entity replacement text.</summary>
    public string? InnermostEntityName { get; }

    /// <summary>Returns a copy for input outside entity replacement text with the byte offset, or this instance when it already has one or sits in an entity.</summary>
    internal XmlDiagnostic WithByteOffset(long? byteOffset) =>
        byteOffset is null || ByteOffset is not null || EntityDepth != 0
            ? this
            : new XmlDiagnostic(Code, Position, byteOffset);

    /// <summary>Gets the default message of the code.</summary>
    public string Message => Code.Message;
}
