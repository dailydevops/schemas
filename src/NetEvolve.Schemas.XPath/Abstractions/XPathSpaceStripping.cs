namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>The values of the <c>strip-space</c> option of a document load (XPath 4.0 <c>fn:doc</c>, XSLT 4.0 <c>document</c>).</summary>
public enum XPathSpaceStripping
{
    /// <summary>Whitespace-only text nodes are stripped or preserved as an external control decides, such as the <c>xsl:strip-space</c> declarations of a package; without one, they are preserved. This is the default.</summary>
    Conditional = 0,

    /// <summary>All whitespace-only text nodes are preserved, unless DTD or XSD validation marks them as ignorable.</summary>
    None = 1,

    /// <summary>All whitespace-only text nodes are stripped, except in the scope of <c>xml:space="preserve"</c> or where XSD validation finds simple content.</summary>
    All = 2,
}
