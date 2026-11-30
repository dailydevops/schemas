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
    /// Gets the number of entity frames that were open where the error was found: zero for input outside entity
    /// replacement text, one inside the replacement text of a referenced entity, two inside an entity that it references.
    /// </summary>
    public int EntityDepth { get; }

    /// <summary>Gets the name of the innermost open entity, or <see langword="null"/> when the error is outside entity replacement text.</summary>
    public string? InnermostEntityName { get; }

    /// <summary>Gets the default message of the code.</summary>
    public string Message => Code.Message;
}
