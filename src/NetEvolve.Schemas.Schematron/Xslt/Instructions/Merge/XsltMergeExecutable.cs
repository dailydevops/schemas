namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:merge</c> (XSLT 3.0 section 15): reads every merge input into a bounded buffer with the focus of the instruction, evaluates the
/// merge keys of every item, checks that every input is in key order (or sorts it first), and merges the inputs. The items with equal
/// keys form one merge group; the merge action runs once per group in key order, with the current merge group and key bound for it.
/// Ties are ordered by source, then by input, then by position, so the merge is stable. Every group is a cancellation point.
/// </summary>
/// <remarks>
/// Limitation: the next group is found by scanning the heads of all inputs, which is linear in the number of inputs per item; the
/// number of inputs is small in practice, and a heap is the upgrade when a merge of very many inputs matters. The focus of the merge
/// action is the focus of the instruction.
/// </remarks>
internal sealed class XsltMergeExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly MergeSource[] _sources;
    private readonly XsltBodyExecutable _action;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltMergeExecutable(
        MergeSource[] sources,
        XsltBodyExecutable action,
        int slotEnd,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(action);

        _sources = sources;
        _action = action;
        _location = location;
        SlotEnd = slotEnd;
        var slots = new SlotSet().Add(action);
        foreach (var source in sources)
        {
            _ = slots.Add(source.ForEachItem).Add(source.ForEachSource).Add(source.Loader).Add(source.Select);
            foreach (var key in source.Keys)
            {
                _ = slots.Add(key);
            }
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

        if (frame.Run is not IXsltFunctionRun { FunctionCalls: XsltFunctionHost host })
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    "The run of the binding cannot hold the current merge group and key, which xsl:merge binds.",
                    _location
                )
            );
        }

        var inputs = new List<MergeInput>();
        for (var s = 0; s < _sources.Length; s++)
        {
            if (TryReadSource(frame, s, inputs) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        var caller = host.Caller;
        var outer = caller.Merge;
        try
        {
            return TryMerge(frame, caller, sink, inputs);
        }
        finally
        {
            caller.Merge = outer;
        }
    }

    private QueryStatus TryReadSource(XsltFrame frame, int index, List<MergeInput> inputs)
    {
        var source = _sources[index];
        if (source.ForEachSource is not null)
        {
            return TryReadDocuments(frame, index, source, inputs);
        }

        if (source.ForEachItem is null)
        {
            return TryReadInput(frame, index, frame.Focus, inputs);
        }

        using var each = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(source.ForEachItem, frame.Focus, each) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (each.Overflow)
        {
            return Limit(frame, "for-each-item of an xsl:merge-source");
        }

        for (var i = 0; i < each.Count; i++)
        {
            var item = each.Get(i);
            var focus = QueryFocus.ForItem(in item, i + 1, -1, each);
            if (TryReadInput(frame, index, focus, inputs) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        return QueryStatus.Ok;
    }

    // for-each-source: every URI is loaded through document(), so through the resolver and its limits, and its document node is the
    // focus of select.
    private QueryStatus TryReadDocuments(XsltFrame frame, int index, MergeSource source, List<MergeInput> inputs)
    {
        using var uris = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(source.ForEachSource!, frame.Focus, uris) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (uris.Overflow)
        {
            return Limit(frame, "for-each-source of an xsl:merge-source");
        }

        for (var i = 0; i < uris.Count; i++)
        {
            var uri = uris.Get(i);
            using var documents = new ItemBuffer(frame.MaxSequenceLength);
            if (
                frame.Run.TryEvaluate(source.Loader!, QueryFocus.ForItem(in uri, i + 1, -1, uris), documents)
                == QueryStatus.Problem
            )
            {
                return QueryStatus.Problem;
            }

            for (var d = 0; d < documents.Count; d++)
            {
                var document = documents.Get(d);
                if (
                    TryReadInput(frame, index, QueryFocus.ForItem(in document, d + 1, -1, documents), inputs)
                    == QueryStatus.Problem
                )
                {
                    return QueryStatus.Problem;
                }
            }
        }

        return QueryStatus.Ok;
    }

    // Evaluates select with a focus into one input, evaluates the keys of its items, and puts it in key order.
    private QueryStatus TryReadInput(XsltFrame frame, int index, QueryFocus focus, List<MergeInput> inputs)
    {
        var source = _sources[index];
        using var items = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(source.Select, in focus, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (items.Overflow)
        {
            return Limit(frame, "select of an xsl:merge-source");
        }

        var width = source.Keys.Length;
        var input = new MergeInput(index, items.Count, width);
        using var key = new ItemBuffer(1);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items.Get(i);
            var keyFocus = QueryFocus.ForItem(in item, i + 1, -1, items);
            input.Items[i] = item;
            for (var k = 0; k < width; k++)
            {
                if (
                    XsltSorter.TryEvaluateKey(
                        frame,
                        source.Keys[k],
                        source.Keys[k].AsText,
                        source.Keys[k].AsNumber,
                        in keyFocus,
                        key,
                        out var value
                    ) == QueryStatus.Problem
                )
                {
                    return QueryStatus.Problem;
                }

                input.Values[(i * width) + k] = value;
                input.Raw[(i * width) + k] = key.Count == 0 ? default : key.Get(0);
            }
        }

        if (source.SortBeforeMerge)
        {
            if (!input.TrySort(_sources[0].Keys))
            {
                return Incomparable(frame, source);
            }
        }
        else if (!input.TryCheckOrder(_sources[0].Keys, out var unsorted))
        {
            return unsorted
                ? frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        "An input of xsl:merge is not in the order of its merge keys (XTDE2220).",
                        _location,
                        "XTDE2220"
                    )
                )
                : Incomparable(frame, source);
        }

        inputs.Add(input);
        return QueryStatus.Ok;
    }

    private QueryStatus TryMerge(
        XsltFrame frame,
        XsltFunctionCaller caller,
        ISequenceSink sink,
        List<MergeInput> inputs
    )
    {
        var keys = _sources[0].Keys;
        var cursors = new int[inputs.Count];
        var all = new List<XdmItem>();
        var bySource = new List<XdmItem>[_sources.Length];
        for (var s = 0; s < bySource.Length; s++)
        {
            bySource[s] = [];
        }

        while (true)
        {
            var best = -1;
            for (var n = 0; n < inputs.Count; n++)
            {
                if (cursors[n] >= inputs[n].Items.Length)
                {
                    continue;
                }

                if (best < 0)
                {
                    best = n;
                    continue;
                }

                var order = MergeInput.Compare(inputs[n], cursors[n], inputs[best], cursors[best], keys, out var ok);
                if (!ok)
                {
                    return Incomparable(frame, _sources[inputs[n].Source]);
                }

                if (order < 0)
                {
                    best = n;
                }
            }

            if (best < 0)
            {
                return QueryStatus.Ok;
            }

            frame.CancellationToken.ThrowIfCancellationRequested();
            all.Clear();
            foreach (var list in bySource)
            {
                list.Clear();
            }

            var reference = inputs[best];
            var referenceAt = cursors[best];
            for (var n = 0; n < inputs.Count; n++)
            {
                while (cursors[n] < inputs[n].Items.Length)
                {
                    var order = MergeInput.Compare(inputs[n], cursors[n], reference, referenceAt, keys, out var ok);
                    if (!ok)
                    {
                        return Incomparable(frame, _sources[inputs[n].Source]);
                    }

                    if (order != 0)
                    {
                        break;
                    }

                    all.Add(inputs[n].Items[cursors[n]]);
                    bySource[inputs[n].Source].Add(inputs[n].Items[cursors[n]]);
                    cursors[n]++;
                }
            }

            caller.Merge = new XsltMergeState(
                XdmSequence.Create(all.ToArray()),
                Array.ConvertAll(_sources, source => source.Name),
                Array.ConvertAll(bySource, list => XdmSequence.Create(list.ToArray())),
                reference.KeyOf(referenceAt)
            );
            if (_action.TryExecute(frame, sink) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }
    }

    private QueryStatus Limit(XsltFrame frame, string what) =>
        frame.Fail(
            new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationLimitStop,
                $"The {what} has more than the limit of {frame.MaxSequenceLength} items.",
                _location
            )
        );

    private static QueryStatus Incomparable(XsltFrame frame, MergeSource source) =>
        frame.Fail(
            new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationFailed,
                "The values of a merge key cannot be compared with each other, because they are of types that the XPath lt operator does not compare.",
                source.Keys[0].Location
            )
        );
}
