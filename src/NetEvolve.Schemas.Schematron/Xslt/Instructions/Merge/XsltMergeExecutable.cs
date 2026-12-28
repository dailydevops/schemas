namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:merge</c> (XSLT 3.0 section 15): reads every merge input into a bounded buffer with the focus of the instruction, evaluates the
/// merge keys of every item, checks that every input is in key order (or sorts it first), and merges the inputs. The items with equal
/// keys form one merge group; the merge action runs once per group in key order, with the current merge group and key bound for it.
/// Ties are ordered by source, then by input, then by position, so the merge is stable. Every group is a cancellation point.
/// </summary>
/// <remarks>
/// Limitation: the next group is found by scanning the heads of all inputs, which is linear in the number of inputs per group; the
/// scan is charged to the work budget of the run, the number of inputs and the items over all of them are bounded by the sequence
/// limit, and a heap is the upgrade when a merge of very many inputs matters. The focus of the merge action is the focus of the
/// instruction.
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

    internal MergeSource[] Sources => _sources;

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
        var read = new ReadTotal();
        try
        {
            for (var s = 0; s < _sources.Length; s++)
            {
                if (TryReadSource(frame, s, inputs, read) == QueryStatus.Problem)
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
        finally
        {
            foreach (var document in read.Readers)
            {
                document.Dispose();
            }
        }
    }

    private QueryStatus TryReadSource(XsltFrame frame, int index, List<MergeInput> inputs, ReadTotal read)
    {
        var source = _sources[index];
        if (source.ForEachSource is not null)
        {
            return TryReadDocuments(frame, index, source, inputs, read);
        }

        if (source.ForEachItem is null)
        {
            return TryReadInput(frame, index, frame.Focus, inputs, read);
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
            if (TryReadInput(frame, index, focus, inputs, read) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        return QueryStatus.Ok;
    }

    // for-each-source: every URI is loaded through document(), so through the resolver and its limits, and its document node is the
    // focus of select.
    private QueryStatus TryReadDocuments(
        XsltFrame frame,
        int index,
        MergeSource source,
        List<MergeInput> inputs,
        ReadTotal read
    )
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
            if (
                source.Streamed is { } streamed
                && frame.Run is IXsltStreamingRun run
                && TryResolveStreamed(frame, streamed, in uri, i + 1, uris, out var absolute)
            )
            {
                if (inputs.Count >= frame.MaxSequenceLength)
                {
                    return Limit(frame, "number of inputs of an xsl:merge");
                }

                var document = new StreamedDocumentReader(frame, run, absolute, streamed.Depth, null, _location);
                read.Readers.Add(document);
                inputs.Add(
                    new MergeInput(index, 0, source.Keys.Length)
                    {
                        Reader = (out MergeInput? next) => TryReadWindow(frame, index, document, out next),
                    }
                );
                continue;
            }

            using var documents = new ItemBuffer(frame.MaxSequenceLength);
            if (
                frame.Run.TryEvaluate(source.Loader!, QueryFocus.ForItem(in uri, i + 1, -1, uris), documents)
                == QueryStatus.Problem
            )
            {
                // validation: the FODC0014 of the load is the type error of the attribute.
                return source.InvalidCode is not null && frame.Run.GetProblem() is { Constraint: "FODC0014" } invalid
                    ? frame.Fail(
                        new SchematronProblem(
                            invalid.Code,
                            invalid.Message,
                            invalid.Location,
                            source.InvalidCode,
                            invalid.ErrorNamespace,
                            invalid.IsUncatchable
                        )
                    )
                    : QueryStatus.Problem;
            }

            for (var d = 0; d < documents.Count; d++)
            {
                var loaded = documents.Get(d);
                if (
                    TryReadInput(frame, index, QueryFocus.ForItem(in loaded, d + 1, -1, documents), inputs, read)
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
    private QueryStatus TryReadInput(
        XsltFrame frame,
        int index,
        QueryFocus focus,
        List<MergeInput> inputs,
        ReadTotal read
    )
    {
        // Every input stays buffered with its keys until the merge ends, so the number of inputs and the items over all of them are
        // bounded by the sequence limit as well as the items of one input.
        if (inputs.Count >= frame.MaxSequenceLength)
        {
            return Limit(frame, "number of inputs of an xsl:merge");
        }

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

        read.Items += items.Count;
        if (read.Items > frame.MaxSequenceLength)
        {
            return Limit(frame, "items of all inputs of an xsl:merge");
        }

        if (TryBuildInput(frame, index, items, out var input) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (source.SortBeforeMerge)
        {
            if (!input.TrySort(_sources[0].Keys))
            {
                return Incomparable(frame, source);
            }
        }
        else if (TryCheckOrder(frame, source, input) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        inputs.Add(input);
        return QueryStatus.Ok;
    }

    // Evaluates the merge keys of every item of an input.
    private QueryStatus TryBuildInput(XsltFrame frame, int index, ItemBuffer items, out MergeInput input)
    {
        var source = _sources[index];
        var width = source.Keys.Length;
        input = new MergeInput(index, items.Count, width);
        using var key = XsltSorter.NewKeyBuffer(frame, source.Keys);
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
                var raw = new XdmItem[key.Count];
                for (var n = 0; n < raw.Length; n++)
                {
                    raw[n] = key.Get(n);
                }

                input.Raw[(i * width) + k] = raw;
            }
        }

        return QueryStatus.Ok;
    }

    // An input must not have an item after an item with a greater key (XTDE2220).
    private QueryStatus TryCheckOrder(XsltFrame frame, MergeSource source, MergeInput input)
    {
        if (input.TryCheckOrder(_sources[0].Keys, out var unsorted))
        {
            return QueryStatus.Ok;
        }

        return unsorted ? Unsorted(frame) : Incomparable(frame, source);
    }

    private QueryStatus Unsorted(XsltFrame frame) =>
        frame.Fail(
            new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationFailed,
                "An input of xsl:merge is not in the order of its merge keys (XTDE2220).",
                _location,
                "XTDE2220"
            )
        );

    // A streamed input: the URI is resolved as the instruction of a streamed source does, and a reference that cannot be streamed
    // (a fragment identifier, a value that is not a string) is read on a tree, so that its result and errors are those of the tree.
    private static bool TryResolveStreamed(
        XsltFrame frame,
        StreamedMergeSource streamed,
        in XdmItem uri,
        int position,
        ItemBuffer uris,
        out string absolute
    )
    {
        absolute = string.Empty;
        // document(.) resolves a node against its own base URI, which only the tree evaluation knows.
        if (uri.TryGetNode(out _))
        {
            return false;
        }

        using var items = new ItemBuffer(2);
        if (
            frame.Run.TryEvaluate(streamed.Uri, QueryFocus.ForItem(in uri, position, -1, uris), items)
            == QueryStatus.Problem
        )
        {
            // The tree evaluation meets the same error and reports it.
            _ = frame.TakeProblem();
            return false;
        }

        if (items.Count != 1 || !items.Get(0).TryGetString(out var text) || text.AsSpan().IndexOf('#') >= 0)
        {
            return false;
        }

        absolute = text ?? string.Empty;
        return Uri.IsWellFormedUriString(text, UriKind.Absolute);
    }

    // The items of the next burst that has any, with their keys, checked to be in order.
    private QueryStatus TryReadWindow(XsltFrame frame, int index, StreamedDocumentReader document, out MergeInput? next)
    {
        next = null;
        var source = _sources[index];
        while (document.MoveNext(out var burst))
        {
            frame.CancellationToken.ThrowIfCancellationRequested();
            using var items = new ItemBuffer(frame.MaxSequenceLength);
            if (frame.Run.TryEvaluate(source.Select, burst, items) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (items.Overflow)
            {
                return Limit(frame, "select of an xsl:merge-source");
            }

            if (items.Count == 0)
            {
                continue;
            }

            if (
                TryBuildInput(frame, index, items, out var window) == QueryStatus.Problem
                || TryCheckOrder(frame, source, window) == QueryStatus.Problem
            )
            {
                return QueryStatus.Problem;
            }

            next = window;
            return QueryStatus.Ok;
        }

        return document.Failed ? QueryStatus.Problem : QueryStatus.Ok;
    }

    // Whether the input has an item at the cursor; a streamed input reads its next window when the cursor is past the current one.
    private QueryStatus TryHead(XsltFrame frame, MergeInput input, ref int cursor, out bool has)
    {
        has = false;
        while (cursor >= input.Items.Length)
        {
            if (input.Reader is not { } reader)
            {
                return QueryStatus.Ok;
            }

            if (reader(out var next) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (next is null)
            {
                input.Reader = null;
                return QueryStatus.Ok;
            }

            if (input.Items.Length > 0)
            {
                var order = MergeInput.Compare(
                    input,
                    input.Items.Length - 1,
                    next,
                    0,
                    _sources[0].Keys,
                    out var comparable
                );
                if (!comparable)
                {
                    return Incomparable(frame, _sources[input.Source]);
                }

                if (order > 0)
                {
                    return Unsorted(frame);
                }
            }

            input.Replace(next);
            cursor = 0;
        }

        has = true;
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
            // The scan of the heads is linear in the inputs for every group, so it is charged to the budget of the run.
            if (frame.TryCharge(inputs.Count, _location) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            var best = -1;
            for (var n = 0; n < inputs.Count; n++)
            {
                if (TryHead(frame, inputs[n], ref cursors[n], out var head) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }

                if (!head)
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

            // A streamed input moves on to its next window while the group is formed, so the group is compared with a copy of its first item.
            var reference = inputs[best].Snapshot(cursors[best]);
            for (var n = 0; n < inputs.Count; n++)
            {
                while (true)
                {
                    if (TryHead(frame, inputs[n], ref cursors[n], out var head) == QueryStatus.Problem)
                    {
                        return QueryStatus.Problem;
                    }

                    if (!head)
                    {
                        break;
                    }

                    var order = MergeInput.Compare(inputs[n], cursors[n], reference, 0, keys, out var ok);
                    if (!ok)
                    {
                        return Incomparable(frame, _sources[inputs[n].Source]);
                    }

                    if (order != 0)
                    {
                        break;
                    }

                    if (all.Count >= frame.MaxSequenceLength)
                    {
                        return Limit(frame, "merge group of an xsl:merge");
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
                reference.KeyOf(0)
            );
            if (_action.TryExecute(frame, sink) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }
    }

    // The items that the inputs of one merge hold together; one instance per execution, since the executable is shared by runs.
    private sealed class ReadTotal
    {
        internal long Items { get; set; }

        // The documents that are read while the merge runs; they are disposed when it ends.
        internal List<StreamedDocumentReader> Readers { get; } = [];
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
