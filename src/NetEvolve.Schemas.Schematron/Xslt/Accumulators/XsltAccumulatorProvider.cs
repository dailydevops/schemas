namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Arguments;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Library.Core;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The accumulator values of one run (XSLT 3.0 section 18.2). The values of an accumulator are computed lazily, on the first
/// <c>accumulator-before</c> or <c>accumulator-after</c> call for a tree, and once per tree and accumulator: one pass in document
/// order applies the rules and records the pre-descent value (after the start rules of the node, before its children)
/// and the post-descent value (after the end rules of the node, which come after its descendants) of every node. Attribute and
/// namespace nodes are not visited and no rule matches them: they take the pre-descent value of their parent element, before and
/// after (XSLT 3.0 section 18.2). Not thread-safe: one provider per run, as the run is.
/// </summary>
/// <remarks>
/// The state of a tree holds two sequences per node, so its size is proportional to the number of nodes (ponytail: no sharing of
/// equal values, a streaming implementation could keep the values per rule firing instead). A rule that reads its own accumulator
/// for the tree under construction is the circularity error XTDE3400; <c>$value</c> and the locals of the rules take slots that a
/// stylesheet function of the same run also uses, so a build saves the slots it uses and restores them, which lets a function call
/// an accumulator function.
/// </remarks>
internal sealed partial class XsltAccumulatorProvider
{
    private readonly XsltAccumulatorTable _table;
    private readonly XsltCallDepth? _scope;
    private readonly IPatternMatcher _matcher;
    private readonly IXsltFunctionRun _run;
    private readonly ISlotBinder _binder;
    private readonly XmlNameTable _names;
    private readonly CancellationToken _cancellationToken;
    private readonly XsltFrame _frame;
    private readonly Dictionary<(XPathNode Root, XPathQName Name), Dictionary<XPathNode, Values>> _states = [];
    private readonly HashSet<(XPathNode Root, XPathQName Name)> _building = [];
    private ItemSequenceSink? _spare;
    private SchematronProblem _problem;
    private long _retained;

    /// <summary>Initializes a new instance of the <see cref="XsltAccumulatorProvider"/> class.</summary>
    /// <param name="table">The accumulators of the schema.</param>
    /// <param name="matcher">The shared pattern matcher that matches the nodes against the rules.</param>
    /// <param name="run">The run that evaluates the rules and holds the slot values.</param>
    /// <param name="binder">The binder of the schema-level slots that the rules read.</param>
    /// <param name="names">The name table of the run, for the sequences that a rule builds.</param>
    /// <param name="scope">The counter that holds the package whose component runs, or <see langword="null"/> when no package is used.</param>
    /// <param name="cancellationToken">The token checked for every node of a build.</param>
    /// <exception cref="System.ArgumentNullException">An argument other than the token is <see langword="null"/>.</exception>
    internal XsltAccumulatorProvider(
        XsltAccumulatorTable table,
        IPatternMatcher matcher,
        IXsltFunctionRun run,
        ISlotBinder binder,
        XmlNameTable names,
        XsltCallDepth? scope = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(matcher);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(binder);
        ArgumentNullException.ThrowIfNull(names);

        _table = table;
        _matcher = matcher;
        _run = run;
        _binder = binder;
        _names = names;
        _cancellationToken = cancellationToken;
        _scope = scope;
        _frame = new XsltFrame(run, cancellationToken);
    }

    /// <summary>Sets the sink of <c>xsl:message</c> of the rules; <see langword="null"/> drops the messages.</summary>
    internal IXsltMessageSink? Messages
    {
        set => _frame.Messages = value;
    }

    /// <summary>Gets the package whose component runs, empty for the stylesheet: the accumulators of a package are private to it (#2344).</summary>
    internal string Owner => _scope?.Owner ?? string.Empty;

    /// <summary>Gets the number of passes made so far: one per accumulator and tree that was asked for.</summary>
    internal int Builds { get; private set; }

    /// <summary>Gets the problem of the last call that returned <see cref="QueryStatus.Problem"/>.</summary>
    /// <returns>The problem.</returns>
    internal SchematronProblem GetProblem() => _problem;

    /// <summary>Reads the value of an accumulator for a node.</summary>
    /// <param name="name">The expanded name of the accumulator.</param>
    /// <param name="node">The node.</param>
    /// <param name="after"><see langword="true"/> for the post-descent value (<c>accumulator-after</c>), <see langword="false"/> for the pre-descent value.</param>
    /// <param name="value">The value when the result is <see cref="QueryStatus.Ok"/>.</param>
    /// <returns><see cref="QueryStatus.Problem"/> for an undeclared accumulator (XTDE3340), a circular definition (XTDE3400), or a failure of a rule; read the problem with <see cref="GetProblem"/>.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="node"/> is no node.</exception>
    /// <exception cref="System.OperationCanceledException">The token of the provider is canceled during a build.</exception>
    internal QueryStatus TryGet(in XPathQName name, in XPathNode node, bool after, out XdmSequence value)
    {
        ArgumentNullException.ThrowIfNull(node.Tree);

        value = XdmSequence.Empty;
        if (!_table.TryGet(in name, out var accumulator))
        {
            return Fail("XTDE3340", $"The accumulator '{name}' is not declared by an xsl:accumulator element.");
        }

        var root = node;
        for (var parent = root.Parent(); !parent.IsEmpty(); parent = root.Parent())
        {
            root = parent;
        }

        var key = (root, name);
        if (!_states.TryGetValue(key, out var state))
        {
            if (_streamed.Contains(root))
            {
                return Fail(
                    "XTDE3362",
                    $"The accumulator '{name}' is not applicable to the streamed document: use-accumulators does not name it."
                );
            }

            if (!_building.Add(key))
            {
                return Fail(
                    "XTDE3400",
                    $"The definition of the accumulator '{name}' is circular: a rule reads its own value."
                );
            }

            QueryStatus built;
            try
            {
                built = TryBuild(accumulator, in root, out state);
            }
            finally
            {
                _ = _building.Remove(key);
            }

            if (built == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            _states.Add(key, state);
            Builds++;
        }

        // An attribute or namespace node is not visited: it takes the pre-descent value of its parent element, before and after.
        var attached = node.Kind is XdmNodeKind.Attribute or XdmNodeKind.Namespace;
        var values = state[attached ? node.Parent() : node];
        value = after && !attached ? values.After : values.Before;
        return QueryStatus.Ok;
    }

    private QueryStatus TryBuild(
        XsltAccumulatorComponent accumulator,
        in XPathNode root,
        out Dictionary<XPathNode, Values> state
    )
    {
        state = [];
        if (_binder.EnsureBound(accumulator.ReferencedSlots) == QueryStatus.Problem)
        {
            _problem = _frame.TakeProblem();
            return QueryStatus.Problem;
        }

        var saved = Save(accumulator);

        // A build that starts inside a rule of another one counts its own values.
        var outer = _retained;
        _retained = 0;
        try
        {
            return Walk(accumulator, in root, state);
        }
        finally
        {
            _retained = outer;
            Restore(accumulator, saved);
        }
    }

    // Document order: a node, then its children. The walk climbs by the parent, so a deep document needs no stack.
    private QueryStatus Walk(
        XsltAccumulatorComponent accumulator,
        in XPathNode root,
        Dictionary<XPathNode, Values> state
    )
    {
        var sink = _spare ?? new ItemSequenceSink(_names);
        _spare = null;
        var status = TryInitial(accumulator, in root, sink, out var value);
        sink.Reset();
        _spare = sink;
        if (status == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        return WalkSubtree(accumulator, in root, ref value, state);
    }

    private QueryStatus WalkSubtree(
        XsltAccumulatorComponent accumulator,
        in XPathNode root,
        ref XdmSequence value,
        Dictionary<XPathNode, Values> state
    )
    {
        var node = root;
        while (true)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (TryEnter(accumulator, in node, ref value, out var before) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            state[node] = new Values(before, default);
            var next = node.FirstChild();
            while (next.IsEmpty())
            {
                if (TryLeave(accumulator, in node, ref value) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }

                state[node] = new Values(state[node].Before, value);
                if (node == root)
                {
                    return QueryStatus.Ok;
                }

                next = node.NextSibling();
                if (next.IsEmpty())
                {
                    node = node.Parent();
                }
            }

            node = next;
        }
    }

    private QueryStatus TryEnter(
        XsltAccumulatorComponent accumulator,
        in XPathNode node,
        ref XdmSequence value,
        out XdmSequence before
    )
    {
        before = default;
        if (TryApply(accumulator, in node, atEnd: false, ref value) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        before = value;
        return QueryStatus.Ok;
    }

    private QueryStatus TryLeave(XsltAccumulatorComponent accumulator, in XPathNode node, ref XdmSequence value) =>
        TryApply(accumulator, in node, atEnd: true, ref value);

    // The initial value is evaluated with a singleton focus on the root node of the tree (XSLT 3.0 section 18.2.1).
    private QueryStatus TryInitial(
        XsltAccumulatorComponent accumulator,
        in XPathNode root,
        ItemSequenceSink sink,
        out XdmSequence value
    )
    {
        value = XdmSequence.Empty;
        var focus = new QueryFocus(root, 1, 1);
        if (_run.TryEvaluate(accumulator.Initial, in focus, sink) == QueryStatus.Problem)
        {
            _problem = _frame.TakeProblem();
            return QueryStatus.Problem;
        }

        return Convert(accumulator, sink.Result, out value);
    }

    // Of the rules of the phase that match, the last in declaration order fires; no match keeps the value.
    private QueryStatus TryApply(
        XsltAccumulatorComponent accumulator,
        in XPathNode node,
        bool atEnd,
        ref XdmSequence value
    )
    {
        var rules = accumulator.Rules;
        var kind = (QueryNodeKinds)(1 << (int)node.Kind);
        for (var i = rules.Length - 1; i >= 0; i--)
        {
            var rule = rules[i];
            if (rule.AtEnd != atEnd || (rule.Match.NodeKinds & kind) == QueryNodeKinds.None)
            {
                continue;
            }

            if (_matcher.Matches(rule.Match, _run, in node, out var matched) == QueryStatus.Problem)
            {
                _problem = _run.GetProblem();
                return QueryStatus.Problem;
            }

            if (matched)
            {
                return TryRun(accumulator, rule, in node, ref value);
            }
        }

        return QueryStatus.Ok;
    }

    // The new value is evaluated with the node as the context item, position 1 of 1, and the previous value as $value.
    private QueryStatus TryRun(
        XsltAccumulatorComponent accumulator,
        XsltAccumulatorRule rule,
        in XPathNode node,
        ref XdmSequence value
    )
    {
        _run.SetValue(accumulator.ValueSlot, in value);
        var sink = _spare ?? new ItemSequenceSink(_names);
        _spare = null;
        var focus = new QueryFocus(node, 1, 1);
        if (rule.Capture && node.Kind == XdmNodeKind.Element)
        {
            // XSLT 4.0, capturing accumulators: the rule sees a snapshot copy of the element; the pattern matched the original.
            focus = new QueryFocus(new XPathNode(SnapshotFunction.Copy(node.Node, true)), 1, 1);
        }

        QueryStatus status;
        if (rule.Use is not null)
        {
            status = _run.TryEvaluate(rule.Use, in focus, sink);
        }
        else
        {
            // A nested build that starts inside the body shares the frame, so the focus of the caller is restored.
            var outer = _frame.Focus;
            _frame.Focus = focus;
            try
            {
                status = rule.Body!.TryExecute(_frame, sink);
            }
            finally
            {
                _frame.Focus = outer;
            }
        }

        if (status == QueryStatus.Problem)
        {
            _problem = _frame.TakeProblem();
            return QueryStatus.Problem;
        }

        var result = sink.Result;

        // The sequence is a copy, so the sink serves the next node; a nested build during the evaluation had its own.
        sink.Reset();
        _spare = sink;
        return Convert(accumulator, result, out value);
    }

    private QueryStatus Convert(XsltAccumulatorComponent accumulator, XdmSequence value, out XdmSequence result)
    {
        result = value;
        if (accumulator.Type is { } type && !type.TryConvert(in value, out result, out var diagnostic, _run))
        {
            return Fail(
                diagnostic.Code,
                $"A value of the accumulator '{accumulator.DisplayName}' does not match the declared type '{type.Text}' (XTTE3390): {diagnostic.Message}"
            );
        }

        // Every value is copied and kept for the node, so a value that grows per node costs the square of the nodes. A value of one
        // item or none needs no sequence of its own and is not counted; a value that a rule does not change is shared, not copied.
        var count = result.Count;
        if (count > XsltFrame.DefaultMaxSequenceLength)
        {
            return Limit(
                $"A value of the accumulator '{accumulator.DisplayName}' has more than the limit of {XsltFrame.DefaultMaxSequenceLength} items."
            );
        }

        if (count > 1)
        {
            _retained += count;
            if (_retained > XsltFrame.DefaultMaxSequenceLength)
            {
                return Limit(
                    $"The values of the accumulator '{accumulator.DisplayName}' for one tree hold more than the limit of {XsltFrame.DefaultMaxSequenceLength} items together."
                );
            }
        }

        return QueryStatus.Ok;
    }

    private SavedSlot[] Save(XsltAccumulatorComponent accumulator)
    {
        var saved = new SavedSlot[accumulator.SlotCount];
        for (var i = 0; i < saved.Length; i++)
        {
            saved[i] = _run.TryGetValue(accumulator.ValueSlot + i, out var value)
                ? new SavedSlot(true, value)
                : default;
        }

        return saved;
    }

    private void Restore(XsltAccumulatorComponent accumulator, SavedSlot[] saved)
    {
        for (var i = 0; i < saved.Length; i++)
        {
            if (saved[i].Bound)
            {
                var value = saved[i].Value;
                _run.SetValue(accumulator.ValueSlot + i, in value);
            }
            else
            {
                _run.ClearValue(accumulator.ValueSlot + i);
            }
        }
    }

    private QueryStatus Fail(string? constraint, string message)
    {
        _problem = new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, message, default, constraint);
        return QueryStatus.Problem;
    }

    private QueryStatus Limit(string message)
    {
        _problem = new SchematronProblem(SchematronDiagnosticCodes.EvaluationLimitStop, message, default);
        return QueryStatus.Problem;
    }

    private readonly struct Values
    {
        internal Values(XdmSequence before, XdmSequence after)
        {
            Before = before;
            After = after;
        }

        internal XdmSequence Before { get; }

        internal XdmSequence After { get; }
    }

    private readonly struct SavedSlot
    {
        internal SavedSlot(bool bound, XdmSequence value)
        {
            Bound = bound;
            Value = value;
        }

        internal bool Bound { get; }

        internal XdmSequence Value { get; }
    }
}
