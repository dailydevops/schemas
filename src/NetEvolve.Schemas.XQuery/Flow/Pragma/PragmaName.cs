namespace NetEvolve.Schemas.XQuery.Flow.Pragma;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The name of one pragma; its content is not kept, because no pragma has a defined meaning in this engine.</summary>
/// <param name="location">The offset and length of the whole pragma in the query text.</param>
/// <param name="prefix">The prefix of the name, or <see langword="null"/> when it has none.</param>
/// <param name="localName">The local part of the name.</param>
internal sealed class PragmaName(SourceSpan location, string? prefix, string localName)
{
    /// <summary>Gets the offset and length of the whole pragma in the query text.</summary>
    public SourceSpan Location { get; } = location;

    /// <summary>Gets the prefix of the name, or <see langword="null"/> when it has none.</summary>
    public string? Prefix { get; } = prefix;

    /// <summary>Gets the local part of the name.</summary>
    public string LocalName { get; } = localName;
}
