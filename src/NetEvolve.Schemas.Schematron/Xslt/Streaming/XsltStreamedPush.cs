namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;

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
