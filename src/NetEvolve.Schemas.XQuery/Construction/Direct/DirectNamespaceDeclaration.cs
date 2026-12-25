namespace NetEvolve.Schemas.XQuery.Construction.Direct;

/// <summary>A validated namespace declaration attribute: <c>xmlns</c> has the empty prefix.</summary>
internal readonly struct DirectNamespaceDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="DirectNamespaceDeclaration"/> struct.</summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="uri">The namespace URI, empty to undeclare the default namespace.</param>
    public DirectNamespaceDeclaration(string prefix, string uri)
    {
        Prefix = prefix;
        Uri = uri;
    }

    /// <summary>Gets the prefix, empty for the default namespace.</summary>
    public string Prefix { get; }

    /// <summary>Gets the namespace URI, empty to undeclare the default namespace.</summary>
    public string Uri { get; }
}
