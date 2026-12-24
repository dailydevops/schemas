namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>One parameter of a stylesheet function: its name, its variable slot, and its <see langword="as"/> type.</summary>
internal sealed class XsltFunctionParameter
{
    internal XsltFunctionParameter(
        string name,
        int slot,
        XsltSequenceType? type,
        DocumentLocation location,
        bool required = true,
        XPathNode element = default
    )
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(slot, 0);

        Name = name;
        Slot = slot;
        Type = type;
        Location = location;
        Required = required;
        Element = element;
    }

    /// <summary>Gets a value indicating whether the argument must be supplied; an optional parameter (XSLT 4.0 <c>required="no"</c>) has a default value.</summary>
    internal bool Required { get; }

    /// <summary>Gets the <c>xsl:param</c> element of an optional parameter, which holds the default value; the default node otherwise.</summary>
    internal XPathNode Element { get; }

    /// <summary>
    /// Gets or sets the compiled default value of an optional parameter: it binds the slot of the parameter, with the focus of the caller
    /// (XSLT 4.0 draft, "Parameters"). <see langword="null"/> for a required parameter and for one without a default, whose value is the
    /// empty sequence.
    /// </summary>
    internal XsltExecutable? Default { get; set; }

    /// <summary>Gets the name as written.</summary>
    internal string Name { get; }

    /// <summary>Gets the variable slot the argument is bound to.</summary>
    internal int Slot { get; }

    /// <summary>Gets the <see langword="as"/> type, or <see langword="null"/> when any value is accepted.</summary>
    internal XsltSequenceType? Type { get; }

    /// <summary>Gets the location of the <c>xsl:param</c> element.</summary>
    internal DocumentLocation Location { get; }
}
