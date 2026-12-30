namespace NetEvolve.Schemas.Schematron;

/// <summary>How a <c>streamable="yes"</c> construct of an <c>xslt3</c> or <c>xslt4</c> schema is compiled (XSLT 3.0 section 19).</summary>
public enum SchematronStreamingMode
{
    /// <summary><c>streamable</c> is ignored.</summary>
    Off = 0,

    /// <summary>What is guaranteed to be streamable is streamed, the rest is evaluated on a tree. Streamed is an <c>xsl:source-document</c> that consists of one <c>xsl:apply-templates</c> in a streamable mode, or one <c>xsl:for-each</c>, <c>xsl:iterate</c>, or <c>xsl:copy-of</c> whose select walks child elements by name.</summary>
    Fallback = 1,

    /// <summary>
    /// A construct that is not guaranteed to be streamable fails the build (XTSE3430). The analysis covers a conservative subset of
    /// <c>xsl:source-document</c> and <c>xsl:accumulator</c>; a streamable <c>xsl:merge-source</c> always fails.
    /// </summary>
    Strict = 2,
}
