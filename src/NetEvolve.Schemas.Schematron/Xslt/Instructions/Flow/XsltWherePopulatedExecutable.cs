namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

/// <summary>
/// <c>xsl:where-populated</c> (XSLT 3.0 section 8.4.1): runs its sequence constructor into an item sink and passes on the items that
/// are not deemed empty, so an element without children or a zero-length text node is dropped.
/// An <c>xsl:attribute</c> or <c>xsl:namespace</c> in the body is not supported yet (#814).
/// </summary>
internal sealed class XsltWherePopulatedExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly XsltBodyExecutable _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltWherePopulatedExecutable(XsltBodyExecutable body, int slotEnd, DocumentLocation location)
    {
        ArgumentNullException.ThrowIfNull(body);

        _body = body;
        SlotEnd = slotEnd;
        _location = location;
        _slots = new SlotSet().Add(body).ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (!ConstructionOutput.TryNewItems(frame, sink, _location, out var items))
        {
            return QueryStatus.Problem;
        }

        if (_body.TryExecute(frame, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var result = items.Result;
        for (var i = 0; i < result.Count; i++)
        {
            var item = result[i];
            if (!XsltVacuity.IsDeemedEmpty(in item))
            {
                sink.Item(in item);
            }
        }

        return ConstructionOutput.Surface(frame, sink, _location);
    }
}
