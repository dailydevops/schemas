namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

/// <summary>The body of an instruction that runs over items that have been read already, in which some navigation is not streamable.</summary>
internal enum StreamBody
{
    /// <summary>Not such a body.</summary>
    None = 0,

    /// <summary>The body of <c>xsl:for-each-group</c>: the current group holds elements of different bursts.</summary>
    Group = 1,

    /// <summary>The body of <c>xsl:merge-action</c>: the current merge group holds items of different documents.</summary>
    Merge = 2,
}
