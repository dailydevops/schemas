namespace NetEvolve.Schemas.XQuery.Construction.Direct;

/// <summary>A resolved name of a direct constructor: the prefix as written, the local name, and the namespace URI.</summary>
internal readonly struct DirectName
{
    /// <summary>Initializes a new instance of the <see cref="DirectName"/> struct.</summary>
    /// <param name="prefix">The prefix, <see langword="null"/> for none.</param>
    /// <param name="localName">The local name.</param>
    /// <param name="namespaceUri">The namespace URI, empty for none.</param>
    public DirectName(string? prefix, string localName, string namespaceUri)
    {
        Prefix = prefix;
        LocalName = localName;
        NamespaceUri = namespaceUri;
    }

    /// <summary>Gets the prefix, <see langword="null"/> for none.</summary>
    public string? Prefix { get; }

    /// <summary>Gets the local name.</summary>
    public string LocalName { get; }

    /// <summary>Gets the namespace URI, empty for none.</summary>
    public string NamespaceUri { get; }
}
