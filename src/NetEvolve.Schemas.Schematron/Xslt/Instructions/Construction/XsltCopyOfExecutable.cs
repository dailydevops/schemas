namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>
/// <c>xsl:copy-of</c>: evaluates <see langword="select"/> into the sink. A tree sink copies the nodes through the Xml pump; an item sink gets a
/// copy of each node in a temporary tree (XSLT 2.0 section 11.9.2).
/// </summary>
internal sealed class XsltCopyOfExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression _select;
    private readonly DocumentLocation _location;
    private readonly bool _copyNamespaces;
    private readonly int[] _slots;

    internal XsltCopyOfExecutable(
        QueryExpression select,
        DocumentLocation location,
        int slotEnd,
        bool copyNamespaces = true
    )
    {
        ArgumentNullException.ThrowIfNull(select);

        _select = select;
        _location = location;
        _copyNamespaces = copyNamespaces;
        SlotEnd = slotEnd;
        _slots = new SlotSet().Add(select).ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    internal QueryExpression Select => _select;

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        // Without the namespace nodes of the source, a tree sink gets the copies of the nodes, which it pumps in turn; a text sink has none.
        if (sink.Kind == SequenceSinkKind.Text || (sink.Kind != SequenceSinkKind.Items && _copyNamespaces))
        {
            return frame.Run.TryEvaluate(_select, frame.Focus, sink) == QueryStatus.Problem
                ? QueryStatus.Problem
                : ConstructionOutput.Surface(frame, sink, _location);
        }

        var copies = new CopySink(frame, sink, _location, _copyNamespaces);
        if (frame.Run.TryEvaluate(_select, frame.Focus, copies) == QueryStatus.Problem || copies.Failed)
        {
            return QueryStatus.Problem;
        }

        return sink.Kind == SequenceSinkKind.Items
            ? QueryStatus.Ok
            : ConstructionOutput.Surface(frame, sink, _location);
    }
}
