namespace NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>The values of the <c>alternate</c> parameter (UTS #10, 4).</summary>
internal enum UcaAlternate
{
    /// <summary>Variable elements count like any other.</summary>
    NonIgnorable,

    /// <summary>Variable elements count at the quaternary level only.</summary>
    Shifted,

    /// <summary>Variable elements do not count.</summary>
    Blanked,
}
