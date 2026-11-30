namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Numbering;

/// <summary>The <c>level</c> attribute of <c>xsl:number</c>.</summary>
internal enum NumberLevel
{
    /// <summary>One number: the position of the nearest counted ancestor-or-self among its siblings.</summary>
    Single,

    /// <summary>One number per counted ancestor-or-self, outermost first.</summary>
    Multiple,

    /// <summary>One number: the count of the counted nodes up to the node in document order.</summary>
    Any,
}
