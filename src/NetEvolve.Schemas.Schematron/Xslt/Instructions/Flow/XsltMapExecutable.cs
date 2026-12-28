namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>xsl:map</c>: runs the constructor, requires every item to be a map, and pushes the union; a shared key is XTDE3365.</summary>
internal sealed class XsltMapExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly XsltBodyExecutable? _body;
    private readonly QueryExpression? _select;
    private readonly QueryExpression? _onDuplicates;
    private readonly bool _keywords;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;
    private readonly XsltSequenceType? _recordType;
    private readonly string _instruction;

    internal XsltMapExecutable(
        XsltBodyExecutable? body,
        QueryExpression? select,
        QueryExpression? onDuplicates,
        bool keywords,
        int slotEnd,
        DocumentLocation location,
        XsltSequenceType? recordType = null,
        string instruction = "xsl:map"
    )
    {
        _recordType = recordType;
        _instruction = instruction;
        _body = body;
        _select = select;
        _onDuplicates = onDuplicates;
        _keywords = keywords;
        SlotEnd = slotEnd;
        _location = location;
        var slots = new SlotSet();
        if (body is not null)
        {
            _ = slots.Add(body);
        }

        if (select is not null)
        {
            _ = slots.Add(select);
        }

        if (onDuplicates is not null)
        {
            _ = slots.Add(onDuplicates);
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

        // The constructor can build nodes (an error here), so it runs into an item sink on the name table of a temporary tree of the output sink.
        if (!ConstructionOutput.TryBeginTree(frame, sink, _location, out var probe))
        {
            return QueryStatus.Problem;
        }

        var items = new ItemSequenceSink(probe.Names);
        _ = sink.EndTree(probe);
        var ran = _select is not null
            ? frame.Run.TryEvaluate(_select, frame.Focus, items)
            : _body!.TryExecute(frame, items);
        if (ran == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        XdmItem combine = default;
        var keyword = string.Empty;
        if (_onDuplicates is not null && !TryEvaluateCombine(frame, out combine, out keyword))
        {
            return QueryStatus.Problem;
        }

        var callFunction = _onDuplicates is not null && keyword.Length == 0;

        var constructed = items.Result;
        var merged = XdmMap.Empty;
        for (var i = 0; i < constructed.Count; i++)
        {
            if (!constructed[i].TryGetFunction(out var function) || function is not XdmMap map)
            {
                return NotMap(frame);
            }

            foreach (var entry in map.Entries())
            {
                if (merged.TryGetEntry(entry.Key, out var existing))
                {
                    if (keyword.Length > 0)
                    {
                        if (!TryApplyKeyword(frame, keyword, existing.Value, entry.Value, out var kept))
                        {
                            return QueryStatus.Problem;
                        }

                        merged = merged.Put(entry.Key, kept);
                        continue;
                    }

                    if (callFunction)
                    {
                        if (!TryCombine(frame, in combine, existing.Value, entry.Value, out var combined))
                        {
                            return QueryStatus.Problem;
                        }

                        merged = merged.Put(entry.Key, combined);
                        continue;
                    }

                    return ConstructionOutput.Error(
                        frame,
                        _location,
                        "XTDE3365",
                        $"Two entries of {_instruction} have the same key."
                    );
                }

                merged = merged.Put(entry.Key, entry.Value);
            }
        }

        if (_recordType is not null)
        {
            // xsl:record: the map is coerced to the labeled record type, which labels it, applies the defaults and the fixed fields, and checks the constraint.
            var value = XdmSequence.Create([XdmItem.FromFunction(merged)]);
            if (!_recordType.TryConvert(in value, out var record, out var diagnostic, frame.Run))
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        $"The map of xsl:record does not match the record type '{_recordType.Text}': {diagnostic.Message}",
                        _location,
                        diagnostic.Code
                    )
                );
            }

            for (var i = 0; i < record.Count; i++)
            {
                sink.Item(record[i]);
            }

            return ConstructionOutput.Surface(frame, sink, _location);
        }

        sink.Item(XdmItem.FromFunction(merged));
        return ConstructionOutput.Surface(frame, sink, _location);
    }

    // The function item is evaluated once, with the focus of the instruction.
    private bool TryEvaluateCombine(XsltFrame frame, out XdmItem combine, out string keyword)
    {
        combine = default;
        keyword = string.Empty;
        using var found = new ItemBuffer(2);
        if (frame.Run.TryEvaluate(_onDuplicates!, frame.Focus, found) == QueryStatus.Problem)
        {
            return false;
        }

        if (_keywords && found.Count == 1 && found.Get(0).TryGetString(out var text) && text is not null)
        {
            keyword = text;
            return true;
        }

        if (found.Count != 1 || found.Get(0).Kind != XdmItemKind.Function)
        {
            _ = ConstructionOutput.Error(
                frame,
                _location,
                "XPTY0004",
                _keywords
                    ? $"The duplicates attribute of {_instruction} must evaluate to a keyword or one function item."
                    : $"The on-duplicates attribute of {_instruction} must evaluate to one function item."
            );
            return false;
        }

        combine = found.Get(0);
        return true;
    }

    private bool TryCombine(
        XsltFrame frame,
        in XdmItem combine,
        in XdmSequence existing,
        in XdmSequence added,
        out XdmSequence combined
    )
    {
        combined = XdmSequence.Empty;
        if (frame.Run is not IXsltFunctionItemRun run)
        {
            _ = ConstructionOutput.Error(
                frame,
                _location,
                "XTDE3365",
                "The query binding cannot call the on-duplicates function."
            );
            return false;
        }

        return run.TryCallFunction(_onDuplicates!, in combine, frame.Focus, [existing, added], out combined)
            == QueryStatus.Ok;
    }

    // The keywords of the duplicates option of map:merge: the first or the last value wins, or the values are concatenated; reject is FOJS0003.
    private bool TryApplyKeyword(
        XsltFrame frame,
        string keyword,
        in XdmSequence existing,
        in XdmSequence added,
        out XdmSequence kept
    )
    {
        kept = existing;
        switch (keyword)
        {
            case "use-first":
            case "use-any":
                return true;
            case "use-last":
                kept = added;
                return true;
            case "combine":
                var all = new XdmItem[existing.Count + added.Count];
                for (var i = 0; i < existing.Count; i++)
                {
                    all[i] = existing[i];
                }

                for (var i = 0; i < added.Count; i++)
                {
                    all[existing.Count + i] = added[i];
                }

                kept = XdmSequence.Create(all);
                return true;
            case "reject":
                _ = ConstructionOutput.Error(
                    frame,
                    _location,
                    "FOJS0003",
                    $"Two entries of {_instruction} have the same key and duplicates is reject."
                );
                return false;
            default:
                _ = ConstructionOutput.Error(
                    frame,
                    _location,
                    "FOJS0005",
                    $"The value '{keyword}' of the duplicates attribute of {_instruction} is not a valid keyword."
                );
                return false;
        }
    }

    private QueryStatus NotMap(XsltFrame frame) =>
        ConstructionOutput.Error(
            frame,
            _location,
            "XTTE3375",
            $"The content of {_instruction} must produce maps only."
        );
}
