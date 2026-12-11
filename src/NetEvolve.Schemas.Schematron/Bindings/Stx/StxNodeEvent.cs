namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

/// <summary>A node as seen by the streaming matcher: only its kind and lexical name, no content and no tree links.</summary>
internal sealed class StxNodeEvent
{
    internal StxNodeEvent(
        StxNodeKind kind,
        string? prefix = null,
        string? localName = null,
        string? namespaceUri = null
    )
    {
        Kind = kind;
        Prefix = prefix;
        LocalName = localName;
        NamespaceUri = namespaceUri;
    }

    /// <summary>Gets the kind.</summary>
    internal StxNodeKind Kind { get; }

    /// <summary>Gets the namespace prefix of an element or attribute, or <see langword="null"/>.</summary>
    internal string? Prefix { get; }

    /// <summary>Gets the namespace name of an element or attribute, or <see langword="null"/> for none.</summary>
    internal string? NamespaceUri { get; }

    /// <summary>Gets the local name of an element or attribute, or the target of a processing instruction.</summary>
    internal string? LocalName { get; }
}
