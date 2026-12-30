namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;

/// <summary>
/// An instruction that takes the bursts of a streamed document one at a time (#2509), so that several of them, the branches of
/// <c>xsl:fork</c>, can read one stream together. The executable is shared by runs, so everything that changes during an execution
/// is held by the <see cref="IXsltStreamedPass"/> that <see cref="Start"/> returns.
/// </summary>
internal interface IXsltStreamedPush
{
    /// <summary>Gets the slots after the last one that the instruction and its body bind.</summary>
    int PushSlotEnd { get; }

    /// <summary>Starts one execution.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <param name="pass">The state of the execution.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the start failed; the frame holds the problem.</returns>
    QueryStatus Start(XsltFrame frame, ISequenceSink sink, out IXsltStreamedPass pass);
}
