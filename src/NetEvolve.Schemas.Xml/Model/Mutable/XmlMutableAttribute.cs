namespace NetEvolve.Schemas.Xml.Model.Mutable;

/// <summary>An attribute of a mutable element: an expanded name with a prefix hint and a value.</summary>
internal readonly struct XmlMutableAttribute(string localName, string namespaceUri, string prefix, string value)
{
    internal string LocalName { get; } = localName;

    internal string NamespaceUri { get; } = namespaceUri;

    internal string Prefix { get; } = prefix;

    internal string Value { get; } = value;
}
