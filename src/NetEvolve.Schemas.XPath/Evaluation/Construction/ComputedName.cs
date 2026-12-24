namespace NetEvolve.Schemas.XPath.Evaluation.Construction;

/// <summary>An expanded name with the prefix it was written with, which the constructed node keeps.</summary>
internal readonly struct ComputedName
{
    /// <summary>Initializes a new instance of the <see cref="ComputedName"/> struct.</summary>
    /// <param name="namespaceUri">The namespace URI, empty for none.</param>
    /// <param name="prefix">The prefix, <see langword="null"/> for none.</param>
    /// <param name="localName">The local name.</param>
    public ComputedName(string namespaceUri, string? prefix, string localName)
    {
        NamespaceUri = namespaceUri;
        Prefix = prefix;
        LocalName = localName;
    }

    /// <summary>Gets the namespace URI, empty for none.</summary>
    public string NamespaceUri { get; }

    /// <summary>Gets the prefix, <see langword="null"/> for none.</summary>
    public string? Prefix { get; }

    /// <summary>Gets the local name.</summary>
    public string LocalName { get; }
}
