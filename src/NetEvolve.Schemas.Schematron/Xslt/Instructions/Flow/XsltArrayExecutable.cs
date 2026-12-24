namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:array</c>: without <c>for-each</c> every item of the value is a member (an <c>xsl:array-member</c> is its own member);
/// with it the value is evaluated once per item with that item as the focus and is one member. A member that mixes a wrapper with
/// other items is XTTE4060.
/// </summary>
internal sealed class XsltArrayExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression? _forEach;
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltArrayExecutable(
        QueryExpression? forEach,
        QueryExpression? select,
        XsltBodyExecutable? body,
        int slotEnd,
        DocumentLocation location
    )
    {
        _forEach = forEach;
        _select = select;
        _body = body;
        SlotEnd = slotEnd;
        _location = location;
        var slots = new SlotSet();
        if (forEach is not null)
        {
            _ = slots.Add(forEach);
        }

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

        var members = new List<XdmSequence>();
        var status = _forEach is null ? TryRunOnce(frame, sink, members) : TryRunForEach(frame, sink, members);
        if (status != QueryStatus.Ok)
        {
            return status;
        }

        sink.Item(XdmArray.Create([.. members]).ToItem());
        return ConstructionOutput.Surface(frame, sink, _location);
    }

    private QueryStatus TryRunOnce(XsltFrame frame, ISequenceSink sink, List<XdmSequence> members)
    {
        if (!XsltArrayValue.TryEvaluate(frame, sink, _select, _body, _location, out var value))
        {
            return QueryStatus.Problem;
        }

        for (var i = 0; i < value.Count; i++)
        {
            var item = value[i];
            members.Add(XsltArrayMembers.TryUnwrap(in item, out var member) ? member : XdmSequence.Create([item]));
        }

        return QueryStatus.Ok;
    }

    private QueryStatus TryRunForEach(XsltFrame frame, ISequenceSink sink, List<XdmSequence> members)
    {
        using var items = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(_forEach!, frame.Focus, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (items.Overflow)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The for-each of xsl:array has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
        }

        var outer = frame.Focus;
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                frame.CancellationToken.ThrowIfCancellationRequested();
                var item = items.Get(i);
                frame.Focus = QueryFocus.ForItem(in item, i + 1, -1, items);
                if (!XsltArrayValue.TryEvaluate(frame, sink, _select, _body, _location, out var value))
                {
                    return QueryStatus.Problem;
                }

                if (!TryMember(in value, out var member))
                {
                    return ConstructionOutput.Error(
                        frame,
                        _location,
                        "XTTE4060",
                        "A member of xsl:array mixes an xsl:array-member with other items."
                    );
                }

                members.Add(member);
            }

            return QueryStatus.Ok;
        }
        finally
        {
            frame.Focus = outer;
        }
    }

    private static bool TryMember(in XdmSequence value, out XdmSequence member)
    {
        member = value;
        var wrapped = 0;
        for (var i = 0; i < value.Count; i++)
        {
            var item = value[i];
            if (XsltArrayMembers.TryUnwrap(in item, out var inner))
            {
                wrapped++;
                member = inner;
            }
        }

        if (wrapped == 0)
        {
            return true;
        }

        if (wrapped == 1 && value.Count == 1)
        {
            return true;
        }

        member = value;
        return false;
    }
}
