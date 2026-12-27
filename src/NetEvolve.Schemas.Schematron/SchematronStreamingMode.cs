namespace NetEvolve.Schemas.Schematron;

/// <summary>How a <c>streamable="yes"</c> construct of an <c>xslt3</c> or <c>xslt4</c> schema is compiled (XSLT 3.0 section 19).</summary>
public enum SchematronStreamingMode
{
    /// <summary><c>streamable</c> is ignored.</summary>
    Off = 0,

    /// <summary>What is guaranteed to be streamable is streamed, the rest is evaluated on a tree. No construct is streamed yet, so every construct is evaluated on a tree.</summary>
    Fallback = 1,

    /// <summary>
    /// A construct that is not guaranteed to be streamable fails the build (XTSE3430). The analysis covers a conservative subset of
    /// <c>xsl:source-document</c> and <c>xsl:accumulator</c>; a streamable <c>xsl:merge-source</c> always fails.
    /// </summary>
    Strict = 2,
}
