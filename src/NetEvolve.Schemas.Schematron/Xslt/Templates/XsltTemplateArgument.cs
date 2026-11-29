namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>An evaluated <c>xsl:with-param</c>: the key of the parameter, the tunnel flag, and the value.</summary>
internal readonly struct XsltTemplateArgument
{
    internal XsltTemplateArgument(string key, bool tunnel, XdmSequence value)
    {
        Key = key;
        Tunnel = tunnel;
        Value = value;
    }

    /// <summary>Gets the expanded name of the parameter, in the form of the variable names of a scope.</summary>
    internal string Key { get; }

    /// <summary>Gets a value indicating whether the value is a tunnel parameter.</summary>
    internal bool Tunnel { get; }

    /// <summary>Gets the value.</summary>
    internal XdmSequence Value { get; }
}
