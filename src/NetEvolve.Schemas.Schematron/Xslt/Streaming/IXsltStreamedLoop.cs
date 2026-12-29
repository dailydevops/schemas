namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;

/// <summary>A loop instruction that can run over the bursts of a streamed document instead of over a selected sequence.</summary>
internal interface IXsltStreamedLoop
{
    /// <summary>Runs the loop over the items that its select finds in each burst of the document.</summary>
    QueryStatus TryExecuteStreamed(XsltFrame frame, ISequenceSink sink, StreamedDocumentReader document);
}
