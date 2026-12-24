namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>What a pattern is compiled for.</summary>
internal enum PatternUse : byte
{
    RuleContext = 0,
    KeyMatch = 1,

    /// <summary>The <c>match</c> attribute of <c>xsl:template</c>, the only use that accepts the item pattern forms of XSLT 4.0.</summary>
    TemplateMatch = 2,
}
