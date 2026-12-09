namespace NetEvolve.Schemas.Schematron.Xslt.UsedPackages;

/// <summary>
/// The visibility of a component of a package (XSLT 3.0 section 3.5.3) in DEF-13. <c>hidden</c> is only the outcome of <c>xsl:accept</c>.
/// </summary>
internal enum XsltVisibility
{
    /// <summary>The component is not accepted by the using package.</summary>
    Hidden,

    /// <summary>The component is usable inside its package only.</summary>
    Private,

    /// <summary>The component is usable by the using package.</summary>
    Public,

    /// <summary>The component is usable by the using package and cannot be overridden.</summary>
    Final,

    /// <summary>The component has no body; every using package must override it (XTSE3040).</summary>
    Abstract,
}
