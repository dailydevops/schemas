namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

/// <summary>An option declaration (XQuery 1.0, section 4.16) with its name expanded.</summary>
internal sealed class XQueryOption
{
    /// <summary>Initializes a new instance of the <see cref="XQueryOption"/> class.</summary>
    /// <param name="namespaceName">The namespace name of the option.</param>
    /// <param name="localName">The local part of the option name.</param>
    /// <param name="value">The value of the option.</param>
    public XQueryOption(string namespaceName, string localName, string value)
    {
        NamespaceName = namespaceName;
        LocalName = localName;
        Value = value;
    }

    /// <summary>Gets the namespace name of the option.</summary>
    public string NamespaceName { get; }

    /// <summary>Gets the local part of the option name.</summary>
    public string LocalName { get; }

    /// <summary>Gets the value of the option.</summary>
    public string Value { get; }
}
