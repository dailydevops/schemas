namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

/// <summary>
/// The outcome of the streamability analysis of one expression or pattern: either its posture and sweep, or the reason the analysis
/// cannot guarantee that it is streamable.
/// </summary>
internal readonly struct StreamAnalysis
{
    private StreamAnalysis(bool isStreamable, StreamPosture posture, StreamSweep sweep, bool leaf, string? reason)
    {
        IsStreamable = isStreamable;
        Posture = posture;
        Sweep = sweep;
        IsLeaf = leaf;
        Reason = reason;
    }

    /// <summary>Gets a value indicating whether the analysis guarantees that the construct is streamable.</summary>
    internal bool IsStreamable { get; }

    /// <summary>Gets the posture; meaningful only when <see cref="IsStreamable"/>.</summary>
    internal StreamPosture Posture { get; }

    /// <summary>Gets the sweep; meaningful only when <see cref="IsStreamable"/>.</summary>
    internal StreamSweep Sweep { get; }

    /// <summary>
    /// Gets a value indicating whether the nodes of a non-grounded result are attributes, whose value is known without reading more of the
    /// stream, so that atomizing them is motionless.
    /// </summary>
    internal bool IsLeaf { get; }

    /// <summary>Gets why the construct is not guaranteed to be streamable, <see langword="null"/> when it is.</summary>
    internal string? Reason { get; }

    /// <summary>Creates the analysis of a streamable construct.</summary>
    /// <param name="posture">The posture.</param>
    /// <param name="sweep">The sweep.</param>
    /// <returns>The analysis.</returns>
    internal static StreamAnalysis Streamable(StreamPosture posture, StreamSweep sweep) =>
        new(true, posture, sweep, false, null);

    /// <summary>Creates the analysis of a streamable construct that selects attributes.</summary>
    /// <param name="posture">The posture.</param>
    /// <param name="sweep">The sweep.</param>
    /// <param name="leaf">Whether the selected nodes are attributes.</param>
    /// <returns>The analysis.</returns>
    internal static StreamAnalysis Streamable(StreamPosture posture, StreamSweep sweep, bool leaf) =>
        new(true, posture, sweep, leaf, null);

    /// <summary>Creates the analysis of a construct that is not guaranteed to be streamable.</summary>
    /// <param name="reason">Why it is not.</param>
    /// <returns>The analysis.</returns>
    internal static StreamAnalysis NotStreamable(string reason) =>
        new(false, StreamPosture.Grounded, StreamSweep.Motionless, false, reason);
}
