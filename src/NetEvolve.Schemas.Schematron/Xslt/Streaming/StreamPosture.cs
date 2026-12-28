namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

/// <summary>
/// The posture of an expression over a streamed document (XSLT 3.0 section 19.3), reduced to the postures the conservative analysis
/// recognizes. The roaming and free-ranging postures of the specification are not a posture here: an expression with such a posture is
/// reported as not streamable.
/// </summary>
internal enum StreamPosture
{
    /// <summary>The value does not depend on the position in the stream: atomic values, and nodes of a tree held in memory.</summary>
    Grounded = 0,

    /// <summary>The value is a sequence of nodes of the stream that are reached by child and attribute steps, one level below the context node.</summary>
    Striding = 1,

    /// <summary>The value is a sequence of nodes of the stream that are reached by descendant steps, at any depth below the context node.</summary>
    Crawling = 2,
}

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
