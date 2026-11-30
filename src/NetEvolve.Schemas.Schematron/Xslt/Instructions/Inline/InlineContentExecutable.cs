namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Inline;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>Runs the content of <c>emph</c>, <c>dir</c>, or <c>span</c> into the sink of the parent.</summary>
internal sealed class InlineContentExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly XsltBodyExecutable _body;
    private readonly int[] _slots;

    internal InlineContentExecutable(XsltBodyExecutable body, int slotEnd)
    {
        ArgumentNullException.ThrowIfNull(body);

        _body = body;
        SlotEnd = slotEnd;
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

        return _body.TryExecute(frame, sink);
    }
}
