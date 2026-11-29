namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// One <c>xsl:param</c> of a named template (XSLT 2.0 section 9.5): the key that a <c>xsl:with-param</c> matches, the slot of the
/// value, the <see langword="as"/> type, the flags, and the default for a call that supplies nothing.
/// </summary>
internal sealed class XsltTemplateParameter
{
    internal XsltTemplateParameter(
        string name,
        string key,
        int slot,
        XsltSequenceType? type,
        bool required,
        bool tunnel,
        XsltBoundValue? defaultValue,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentOutOfRangeException.ThrowIfLessThan(slot, 0);

        Name = name;
        Key = key;
        Slot = slot;
        Type = type;
        Required = required;
        Tunnel = tunnel;
        Default = defaultValue;
        Location = location;
    }

    /// <summary>Gets the name as written.</summary>
    internal string Name { get; }

    /// <summary>Gets the expanded name, in the form of the variable names of a scope.</summary>
    internal string Key { get; }

    /// <summary>Gets the slot the value is bound to.</summary>
    internal int Slot { get; }

    /// <summary>Gets the <see langword="as"/> type, or <see langword="null"/> when any value is accepted.</summary>
    internal XsltSequenceType? Type { get; }

    /// <summary>Gets a value indicating whether the parameter is required.</summary>
    internal bool Required { get; }

    /// <summary>Gets a value indicating whether the parameter takes a tunnel value.</summary>
    internal bool Tunnel { get; }

    /// <summary>Gets the default, or <see langword="null"/> for a required parameter.</summary>
    internal XsltBoundValue? Default { get; }

    /// <summary>Gets the location of the <c>xsl:param</c> element.</summary>
    internal DocumentLocation Location { get; }
}
