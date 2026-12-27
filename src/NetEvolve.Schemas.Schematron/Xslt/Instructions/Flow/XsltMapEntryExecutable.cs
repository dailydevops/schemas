namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>xsl:map-entry</c>: evaluates the key to one atomic item and the value to a sequence, and pushes a map of that one entry.</summary>
internal sealed class XsltMapEntryExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression _rawKey;
    private readonly QueryExpression _key;
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltMapEntryExecutable(
        QueryExpression rawKey,
        QueryExpression key,
        QueryExpression? select,
        XsltBodyExecutable? body,
        int slotEnd,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(rawKey);
        ArgumentNullException.ThrowIfNull(key);

        _rawKey = rawKey;
        _key = key;
        _select = select;
        _body = body;
        SlotEnd = slotEnd;
        _location = location;
        var slots = new SlotSet().Add(key).Add(rawKey);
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

        using var raw = new ItemBuffer(2);
        if (frame.Run.TryEvaluate(_rawKey, frame.Focus, raw) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        for (var i = 0; i < raw.Count; i++)
        {
            if (raw.Get(i).Kind == XdmItemKind.JNode)
            {
                return ConstructionOutput.Error(
                    frame,
                    _location,
                    "XPTY0004",
                    "The key of xsl:map-entry must be one atomic item."
                );
            }
        }

        using var keys = new ItemBuffer(2);
        if (frame.Run.TryEvaluate(_key, frame.Focus, keys) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (keys.Count != 1 || keys.Get(0).Kind is XdmItemKind.Node or XdmItemKind.Function or XdmItemKind.JNode)
        {
            return ConstructionOutput.Error(
                frame,
                _location,
                "XPTY0004",
                "The key of xsl:map-entry must be one atomic item."
            );
        }

        using var values = new ItemBuffer(frame.MaxSequenceLength);
        var status = _select is not null
            ? frame.Run.TryEvaluate(_select, frame.Focus, values)
            : TryRunBody(frame, sink, values);
        if (status == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (values.Overflow)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The value of xsl:map-entry has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
        }

        var list = new XdmItem[values.Count];
        for (var i = 0; i < list.Length; i++)
        {
            list[i] = values.Get(i);
        }

        sink.Item(XdmItem.FromFunction(XdmMap.Empty.Put(keys.Get(0), XdmSequence.Create(list))));
        return ConstructionOutput.Surface(frame, sink, _location);
    }

    // The constructor can build nodes, so it runs into an item sink on the name table of a temporary tree of the output sink.
    private QueryStatus TryRunBody(XsltFrame frame, ISequenceSink sink, ItemBuffer items)
    {
        if (_body is null)
        {
            return QueryStatus.Ok;
        }

        if (!ConstructionOutput.TryBeginTree(frame, sink, _location, out var probe))
        {
            return QueryStatus.Problem;
        }

        var constructed = new ItemSequenceSink(probe.Names);
        _ = sink.EndTree(probe);
        if (_body.TryExecute(frame, constructed) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var result = constructed.Result;
        for (var i = 0; i < result.Count; i++)
        {
            var item = result[i];
            items.Item(in item);
        }

        return QueryStatus.Ok;
    }
}
