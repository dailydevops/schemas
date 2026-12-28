namespace NetEvolve.Schemas.XQuery.Syntax;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The version declaration <c>xquery version "1.0" encoding "..." ;</c> (XQuery 1.0 and 3.0, section 4.1).</summary>
internal sealed class VersionDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="VersionDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="version">The version string with its references decoded, <see langword="null"/> when the declaration has only an encoding (XQuery 3.0).</param>
    /// <param name="encoding">The encoding name, <see langword="null"/> when the declaration has none.</param>
    public VersionDeclaration(SourceSpan location, string? version, string? encoding)
    {
        Location = location;
        Version = version;
        Encoding = encoding;
    }

    /// <summary>Gets the offset and length of the declaration.</summary>
    public SourceSpan Location { get; }

    /// <summary>Gets the version string, <see langword="null"/> when the declaration has none.</summary>
    public string? Version { get; }

    /// <summary>Gets the encoding name, <see langword="null"/> when the declaration has none. The engine reads text, so the name is kept and not applied.</summary>
    public string? Encoding { get; }
}
