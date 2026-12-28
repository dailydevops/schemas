namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Streaming;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:for-each-group</c> (XSLT 2.0 section 14.3): evaluates <see langword="select"/> with the focus of the frame into a bounded buffer
/// (the population), assigns the items to groups, orders the groups by the sort keys when there are some, and runs the body once per
/// group. The focus of the body is the initial item of the group, its position among the initial items in processing order, and the
/// number of groups. The current group and the grouping key are bound through <see cref="IXsltGroupRun"/> for every group, also while
/// a sort key is evaluated, and the ones of the caller are put back when the instruction ends, also when it fails. Every group is a
/// cancellation point, as every iteration of <c>xsl:for-each</c> is (design #150 EP-16).
/// </summary>
internal sealed class XsltForEachGroupExecutable
    : XsltExecutable,
        IXsltSlotReader,
        IXsltLocalSlots,
        IXsltStreamedLoop,
        IXsltStreamedPush
{
    private readonly QueryExpression _select;
    private readonly XsltGrouping _grouping;
    private readonly XsltGroupAttributes _attributes;
    private readonly XsltSortKey[] _keys;
    private readonly XsltBodyExecutable _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltForEachGroupExecutable(
        QueryExpression select,
        XsltGrouping grouping,
        XsltGroupAttributes attributes,
        XsltSortKey[] keys,
        XsltBodyExecutable body,
        int slotEnd,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(grouping);
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(body);

        _select = select;
        _grouping = grouping;
        _attributes = attributes;
        _keys = keys;
        _body = body;
        _location = location;
        SlotEnd = Math.Max(grouping.SlotEnd, XsltSortKey.MaxSlotEnd(keys, slotEnd));
        var slots = new SlotSet().Add(select).Add(grouping.ReferencedSlots).Add(attributes.ReferencedSlots).Add(body);
        foreach (var key in keys)
        {
            _ = slots.Add(key);
        }

        _slots = slots.ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <summary>Gets a value indicating whether the group can be formed while a document is read: it has no sort key and an incremental grouping.</summary>
    internal bool CanStream => _keys.Length == 0 && _grouping.IsIncremental;

    /// <inheritdoc />
    public int PushSlotEnd => SlotEnd;

    /// <inheritdoc />
    public QueryStatus TryExecuteStreamed(XsltFrame frame, ISequenceSink sink, StreamedDocumentReader document) =>
        XsltStreamedPush.Drive(this, frame, sink, document);

    /// <inheritdoc />
    public QueryStatus Start(XsltFrame frame, ISequenceSink sink, out IXsltStreamedPass pass)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        pass = null!;
        if (frame.Run is not IXsltGroupRun run)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    "The run of the binding cannot hold the current group and the grouping key, which xsl:for-each-group binds.",
                    _location
                )
            );
        }

        if (_attributes.TryResolve(frame, in _location, _grouping, out var grouping) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        pass = new StreamedPass(this, frame, run, sink, grouping);
        return QueryStatus.Ok;
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (frame.Run is not IXsltGroupRun run)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    "The run of the binding cannot hold the current group and the grouping key, which xsl:for-each-group binds.",
                    _location
                )
            );
        }

        if (_attributes.TryResolve(frame, in _location, _grouping, out var grouping) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        using var items = new ItemBuffer(frame.MaxSequenceLength);
        var groups = new List<XsltGroup>();
        if (TryForm(frame, grouping, items, groups) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (groups.Count == 0)
        {
            return QueryStatus.Ok;
        }

        // The initial items are the focus of the sort keys and of the body: one item per group, so the size is the number of groups.
        using var initial = new ItemBuffer(groups.Count);
        foreach (var group in groups)
        {
            initial.Item(items.Get(group.Members[0]));
        }

        var outerGroup = run.CurrentGroup;
        var outerKey = run.CurrentGroupingKey;
        var outerFocus = frame.Focus;
        try
        {
            return TryRun(frame, run, sink, new Population(items, initial, groups));
        }
        finally
        {
            frame.Focus = outerFocus;
            run.CurrentGroup = outerGroup;
            run.CurrentGroupingKey = outerKey;
        }
    }

    // Evaluates select into the population and assigns its items to groups.
    private QueryStatus TryForm(XsltFrame frame, XsltGrouping grouping, ItemBuffer items, List<XsltGroup> groups)
    {
        if (frame.Run.TryEvaluate(_select, frame.Focus, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        return items.Overflow
            ? frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The select of xsl:for-each-group has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            )
            : grouping.TryGroup(frame, items, groups);
    }

    // Orders the groups and runs the body once per group in processing order.
    private QueryStatus TryRun(XsltFrame frame, IXsltGroupRun run, ISequenceSink sink, Population population)
    {
        var order = Array.Empty<int>();
        if (
            _keys.Length > 0
            && XsltSorter.TrySort(frame, _keys, population.Initial, out order, i =>
                Bind(run, population.Groups[i], population.Items)
            ) == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        for (var position = 0; position < population.Groups.Count; position++)
        {
            frame.CancellationToken.ThrowIfCancellationRequested();
            var index = _keys.Length == 0 ? position : order[position];
            Bind(run, population.Groups[index], population.Items);
            var first = population.Initial.Get(index);
            frame.Focus = QueryFocus.ForItem(in first, position + 1, -1, population.Initial);
            if (_body.TryExecute(frame, sink) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        return QueryStatus.Ok;
    }

    private static void Bind(IXsltGroupRun run, XsltGroup group, ItemBuffer items)
    {
        run.CurrentGroup = group.GetSequence(items);
        run.CurrentGroupingKey = group.Key;
    }

    // One execution over a streamed document: the open group holds its items until the item that starts the next group, or the end of the
    // document, so memory follows the largest group and not the population. The body runs when its group is complete.
    private sealed class StreamedPass(
        XsltForEachGroupExecutable instruction,
        XsltFrame frame,
        IXsltGroupRun run,
        ISequenceSink sink,
        XsltGrouping grouping
    ) : IXsltStreamedPass, IDisposable
    {
        private readonly XsltGroupCursor _cursor = new(grouping.KeyCapacity(frame));
        private readonly List<XdmItem> _members = [];
        private readonly QueryFocus _outer = frame.Focus;
        private XsltGroup? _open;
        private int _position;
        private int _groups;

        public bool IsDone => false;

        public QueryStatus Accept(in QueryFocus burst)
        {
            using var items = new ItemBuffer(frame.MaxSequenceLength);
            if (frame.Run.TryEvaluate(instruction._select, burst, items) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (items.Overflow)
            {
                return Limit("select of xsl:for-each-group");
            }

            for (var i = 0; i < items.Count; i++)
            {
                frame.CancellationToken.ThrowIfCancellationRequested();
                var item = items.Get(i);
                if (
                    grouping.TryBegin(frame, _cursor, in item, ++_position, items, out var started)
                    == QueryStatus.Problem
                )
                {
                    return QueryStatus.Problem;
                }

                if (started is not null)
                {
                    if (Flush() == QueryStatus.Problem)
                    {
                        return QueryStatus.Problem;
                    }

                    _open = started;
                }

                if (_members.Count >= frame.MaxSequenceLength)
                {
                    return Limit("group of xsl:for-each-group");
                }

                _members.Add(item);
            }

            return QueryStatus.Ok;
        }

        public QueryStatus Finish() => Flush();

        public void Dispose() => _cursor.Dispose();

        // Runs the body over the open group, with the current group, the key, and the focus bound for it, and puts those of the
        // caller back, also when the body fails.
        private QueryStatus Flush()
        {
            if (_open is not { } group || _members.Count == 0)
            {
                return QueryStatus.Ok;
            }

            var members = _members.ToArray();
            _members.Clear();
            _open = null;
            var outerGroup = run.CurrentGroup;
            var outerKey = run.CurrentGroupingKey;
            try
            {
                run.CurrentGroup = XdmSequence.Create(members);
                run.CurrentGroupingKey = group.Key;
                frame.Focus = QueryFocus.ForItem(in members[0], ++_groups, -1);
                return instruction._body.TryExecute(frame, sink);
            }
            finally
            {
                frame.Focus = _outer;
                run.CurrentGroup = outerGroup;
                run.CurrentGroupingKey = outerKey;
            }
        }

        private QueryStatus Limit(string what) =>
            frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The {what} has more than the limit of {frame.MaxSequenceLength} items.",
                    instruction._location
                )
            );
    }

    // The population, its groups, and the initial item of every group, which the sort keys and the body take as their focus.
    private readonly struct Population(ItemBuffer items, ItemBuffer initial, List<XsltGroup> groups)
    {
        internal ItemBuffer Items { get; } = items;

        internal ItemBuffer Initial { get; } = initial;

        internal List<XsltGroup> Groups { get; } = groups;
    }
}
