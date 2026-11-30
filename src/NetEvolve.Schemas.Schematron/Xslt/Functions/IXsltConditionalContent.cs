namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// Marks <c>xsl:on-empty</c> and <c>xsl:on-non-empty</c> (XSLT 3.0 section 8.4): instructions whose result depends on the other
/// instructions of the sequence constructor, which <see cref="XsltBodyExecutable"/> therefore runs in two passes.
/// </summary>
internal interface IXsltConditionalContent
{
    /// <summary>Gets a value indicating whether the instruction is <c>xsl:on-empty</c>; otherwise it is <c>xsl:on-non-empty</c>.</summary>
    bool IsOnEmpty { get; }

    /// <summary>Gets the location of the instruction.</summary>
    DocumentLocation Location { get; }
}
