namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

/// <summary>One <c>xsl:with-param</c> of a compiled <c>xsl:call-template</c>: the key that the parameter of the template matches, the flag, and the value.</summary>
internal sealed class XsltCallArgument
{
    internal XsltCallArgument(string key, string name, bool tunnel, XsltBoundValue value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        Key = key;
        Name = name;
        Tunnel = tunnel;
        Value = value;
    }

    /// <summary>Gets the expanded name, in the form of the variable names of a scope.</summary>
    internal string Key { get; }

    /// <summary>Gets the name as written.</summary>
    internal string Name { get; }

    /// <summary>Gets a value indicating whether the parameter is a tunnel parameter.</summary>
    internal bool Tunnel { get; }

    /// <summary>Gets the value.</summary>
    internal XsltBoundValue Value { get; }
}
