namespace NetEvolve.Schemas.XPath.Functions.Html;

/// <summary>An attribute of a start tag: the name as the parser holds it, the prefix and namespace of an adjusted foreign attribute, and the value.</summary>
internal readonly struct HtmlAttribute
{
    /// <summary>Initializes a new instance of the <see cref="HtmlAttribute"/> struct.</summary>
    /// <param name="name">The local name; for an attribute that is not adjusted, the name as written, in lower case.</param>
    /// <param name="prefix">The prefix of an adjusted foreign attribute, empty for none.</param>
    /// <param name="namespaceUri">The namespace of an adjusted foreign attribute, empty for none.</param>
    /// <param name="value">The value.</param>
    internal HtmlAttribute(string name, string prefix, string namespaceUri, string value)
    {
        Name = name;
        Prefix = prefix;
        NamespaceUri = namespaceUri;
        Value = value;
    }

    /// <summary>Gets the local name.</summary>
    internal string Name { get; }

    /// <summary>Gets the prefix, empty for none.</summary>
    internal string Prefix { get; }

    /// <summary>Gets the namespace, empty for none.</summary>
    internal string NamespaceUri { get; }

    /// <summary>Gets the value.</summary>
    internal string Value { get; }
}
