namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>xsl:array-member</c>: evaluates the member and pushes it as a root JNode for the enclosing <c>xsl:array</c>.</summary>
internal sealed class XsltArrayMemberExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltArrayMemberExecutable(
        QueryExpression? select,
        XsltBodyExecutable? body,
        int slotEnd,
        DocumentLocation location
    )
    {
        _select = select;
        _body = body;
        SlotEnd = slotEnd;
        _location = location;
        var slots = new SlotSet();
        if (select is not null)
        {
            _ = slots.Add(select);
        }

        if (body is not null)
        {
            _ = slots.Add(body);
        }

        _slots = slots.ToArray();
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

        if (!XsltArrayValue.TryEvaluate(frame, sink, _select, _body, _location, out var member))
        {
            return QueryStatus.Problem;
        }

        sink.Item(XsltArrayMembers.Wrap(in member));
        return ConstructionOutput.Surface(frame, sink, _location);
    }
}
