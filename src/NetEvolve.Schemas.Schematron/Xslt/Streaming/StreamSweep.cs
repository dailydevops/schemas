namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

/// <summary>
/// The sweep of an expression over a streamed document (XSLT 3.0 section 19.4): how far the expression reads in the stream. The
/// free-ranging sweep of the specification is not a sweep here: an expression with such a sweep is reported as not streamable.
/// </summary>
internal enum StreamSweep
{
    /// <summary>The expression reads the start tag of the context node and its open ancestors, and nothing after it.</summary>
    Motionless = 0,

    /// <summary>The expression reads the subtree of the context node in one forward pass.</summary>
    Consuming = 1,
}
