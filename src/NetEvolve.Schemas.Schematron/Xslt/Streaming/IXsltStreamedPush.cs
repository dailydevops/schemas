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

/// <summary>One execution of an <see cref="IXsltStreamedPush"/> instruction.</summary>
internal interface IXsltStreamedPass
{
    /// <summary>Gets a value indicating whether the instruction needs no further burst.</summary>
    bool IsDone { get; }

    /// <summary>Takes the next burst.</summary>
    /// <param name="burst">The focus on the document node of the burst.</param>
    QueryStatus Accept(in QueryFocus burst);

    /// <summary>Ends the execution at the end of the document, or when <see cref="IsDone"/>; it produces the result that waited for it.</summary>
    QueryStatus Finish();
}

/// <summary>Runs an instruction over the bursts of a streamed document.</summary>
internal static class XsltStreamedPush
{
    /// <summary>Reads the document burst by burst until the instruction is done.</summary>
    /// <param name="push">The instruction.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <param name="document">The streamed document.</param>
    internal static QueryStatus Drive(
        IXsltStreamedPush push,
        XsltFrame frame,
        ISequenceSink sink,
        StreamedDocumentReader document
    )
    {
        var started = push.Start(frame, sink, out var pass);
        if (started == QueryStatus.Problem)
        {
            (pass as IDisposable)?.Dispose();
            return QueryStatus.Problem;
        }

        try
        {
            while (!pass.IsDone && document.MoveNext(out var burst))
            {
                frame.CancellationToken.ThrowIfCancellationRequested();
                if (pass.Accept(in burst) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            // A document that failed has no result, so nothing that waited for the end of the document is produced.
            return document.Failed ? QueryStatus.Problem : pass.Finish();
        }
        finally
        {
            (pass as IDisposable)?.Dispose();
        }
    }
}
