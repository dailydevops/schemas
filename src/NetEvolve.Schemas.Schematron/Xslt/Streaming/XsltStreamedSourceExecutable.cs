namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A streamed <c>xsl:source-document</c> (#2509): the one instruction of its constructor runs over the bursts of the document. A loop
/// or a fold takes the items of every burst; any other instruction (<c>xsl:copy-of</c>) runs once per burst. The tree executable of the
/// instruction runs instead when the document cannot be streamed: a run without streaming, or a reference with a fragment identifier
/// or one that does not resolve, so that its result and errors stay those of the tree evaluation.
/// </summary>
internal sealed class XsltStreamedSourceExecutable(
    XsltExecutable tree,
    XsltExecutable instruction,
    QueryExpression uri,
    int depth,
    XPathQName[] accumulators,
    DocumentLocation location
) : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => ((IXsltSlotReader)tree).ReferencedSlots;

    /// <inheritdoc />
    public int SlotEnd =>
        Math.Max(((IXsltLocalSlots)tree).SlotEnd, instruction is IXsltLocalSlots locals ? locals.SlotEnd : 0);

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (
            frame.Run is not IXsltStreamingRun run
            || (instruction is XsltApplyTemplatesExecutable apply && !apply.IsStreamed(frame))
            || !TryResolve(frame, out var absolute)
        )
        {
            return tree.TryExecute(frame, sink);
        }

        var pass = frame.Run is IXsltFunctionRun { FunctionCalls: XsltFunctionHost { Accumulators: { } provider } }
            ? provider.BeginStream(accumulators)
            : null;
        using var document = new StreamedDocumentReader(frame, run, absolute, depth, pass, location);
        if (instruction is IXsltStreamedLoop loop)
        {
            return loop.TryExecuteStreamed(frame, sink, document);
        }

        var outer = frame.Focus;
        try
        {
            while (document.MoveNext(out var burst))
            {
                frame.Focus = burst;
                if (instruction.TryExecute(frame, sink) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            return document.Failed ? QueryStatus.Problem : QueryStatus.Ok;
        }
        finally
        {
            frame.Focus = outer;
        }
    }

    private bool TryResolve(XsltFrame frame, out string absolute)
    {
        absolute = string.Empty;
        using var items = new ItemBuffer(2);
        if (frame.Run.TryEvaluate(uri, frame.Focus, items) == QueryStatus.Problem)
        {
            // The tree evaluation meets the same error and reports it.
            _ = frame.TakeProblem();
            return false;
        }

        if (items.Count != 1 || !items.Get(0).TryGetString(out var text) || text.AsSpan().IndexOf('#') >= 0)
        {
            return false;
        }

        absolute = text!;
        return Uri.IsWellFormedUriString(text, UriKind.Absolute);
    }
}
