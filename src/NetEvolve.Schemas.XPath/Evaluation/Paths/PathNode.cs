namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a path expression (XPath 2.0, 3.2): an optional start at the root, then the steps. Each step runs once per
/// item of the previous step, with that item, its position, and the count as the focus; the combined results of a step that are nodes
/// are brought into document order without duplicates, and only when the static ordering flag of that step says it is needed.
/// </summary>
/// <remarks>
/// The flag is computed from the axes of the steps while the node is built, starting from a single context node (XP-54, #191). The
/// last step may deliver atomic values, which are returned as they are. Limitation: a result of two or more items is copied into one
/// array; the intermediate lists are pooled.
/// </remarks>
internal sealed class PathNode : ExecutableNode, IOrderedNodeSequence, IItemListProducer
{
    // A path of more plain steps than this keeps the list pipeline; the walk keeps its per-step state on the stack.
    private const int MaxDirectSteps = 16;

    private const XPathOrderProperties Kept = XPathOrderProperties.Single | XPathOrderProperties.NonNested;

    // The requirements of paths of up to eight steps that need no ordering; never written after creation.
    private static readonly XPathOrderRequirement[][] NoRequirements = CreateNoRequirements();

    // The root as a byte and the flags as bools, so the node is one 56-byte object: a compilation allocates one for each path.
    private readonly byte _root;
    private readonly PathStep[] _steps;
    private readonly XPathOrderRequirement[] _requirements;
    private readonly SourceSpan _location;
    private readonly bool _stopsAtFirst;

    private int _limit;

    // Under V40 a map or an array as the start of a path, or as the result of a step, becomes the root of a new tree of JNodes.
    private bool _implicitJTree;

    // The steps of a path whose truth is all that is asked, in any order: axis steps without a type name or cutoff whose predicates cannot select by position.
    // Null when a step is of another kind. When _isDirect is set the path needs no list pipeline either (plain axis steps whose results need no ordering),
    // and these are the steps of its direct walk.
    private readonly AxisPathStep[]? _existence;
    private readonly bool _isDirect;

    // Whether the last step of the direct walk filters: the walk then enters focuses, and the evaluation restores the one it found.
    private readonly bool _filtered;

    /// <summary>Initializes a new instance of the <see cref="PathNode"/> class.</summary>
    /// <param name="root">How the path starts; <see cref="PathRoot.RootDescendants"/> is handled by the lowering, which adds its step.</param>
    /// <param name="steps">The steps, at least one unless the path starts at the root.</param>
    /// <param name="location">The location of the path in the expression, reported when a result exceeds the sequence size limit; unknown when <see langword="null"/>.</param>
    public PathNode(PathRoot root, PathStep[] steps, SourceSpan? location = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)root, (int)PathRoot.Relative, nameof(root));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)root, (int)PathRoot.RootDescendants, nameof(root));
        ArgumentNullException.ThrowIfNull(steps);
        if (root == PathRoot.Relative)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(steps.Length, 1);
        }

        _root = (byte)root;
        _steps = steps;
        _requirements = Analyze(steps, root == PathRoot.Relative);
        _location = location ?? new SourceSpan(-1, 0);

        // A last step that can only deliver nodes, already in order, is enough once it delivered one: the truth is known.
        var last = steps.Length - 1;
        _stopsAtFirst = last >= 0 && steps[last].CanLimit && _requirements[last] == XPathOrderRequirement.None;
        var direct = CreateDirect(steps, _requirements);
        _isDirect = direct is not null;
        _filtered = direct is not null && direct[direct.Length - 1].Predicates.Count > 0;

        // Plain steps that need no ordering are filterable too, so one array serves both walks.
        _existence = direct ?? CreateDirect(steps, null);
    }

    /// <summary>Gets the number of result nodes that is enough, zero when the path delivers every node.</summary>
    public int Limit => _limit;

    /// <summary>Gets how the path starts.</summary>
    public PathRoot Root => (PathRoot)_root;

    /// <summary>Gets the steps.</summary>
    public IReadOnlyList<PathStep> Steps => _steps;

    /// <summary>Gets the steps as the array of the node, for the optimization stage, which reads it and never changes it.</summary>
    internal PathStep[] StepArray => _steps;

    /// <summary>Creates the same path over other steps.</summary>
    /// <param name="steps">The steps.</param>
    /// <returns>The path.</returns>
    public PathNode WithSteps(PathStep[] steps) =>
        new(Root, steps, _location) { _limit = _limit, _implicitJTree = _implicitJTree };

    /// <summary>Lets a map or an array at the start of the path, or as the result of a step, become the root of a tree of JNodes, as by <c>fn:jtree</c>; the lowering calls it under V40.</summary>
    /// <returns>The path.</returns>
    /// <remarks>A method and not a property: the characterization of the lowered trees renders the properties of the nodes, and this is not part of what a path means before XPath 4.0.</remarks>
    public PathNode WithImplicitJTree()
    {
        _implicitJTree = true;
        return this;
    }

    /// <summary>Lets the path stop reading once it has delivered a prefix of its result.</summary>
    /// <param name="limit">The number of result nodes that is needed, at least one.</param>
    /// <returns>
    /// <see langword="true"/> when the path delivers at least the first <paramref name="limit"/> nodes in document order and may stop soon after;
    /// <see langword="false"/> when it cannot stop early, because its last step is not an axis step without predicates, or its results need a sort,
    /// or when an earlier call limited it below <paramref name="limit"/>.
    /// </returns>
    /// <remarks>
    /// Only the optimization stage calls this, while the expression is compiled and the tree has one owner; evaluation reads the limit and never
    /// changes it, so a compiled tree stays safe for concurrent evaluation. Setting it in place keeps the stage from copying nodes.
    /// </remarks>
    public bool TryLimit(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        var last = _steps.Length - 1;
        if (last < 0 || !_steps[last].CanLimit || _requirements[last] != XPathOrderRequirement.None)
        {
            return false;
        }

        if (_limit == 0)
        {
            _limit = limit;
        }

        return _limit >= limit;
    }

    /// <summary>Gets the location of the path in the expression, reported when a result exceeds the sequence size limit.</summary>
    internal SourceSpan Location => _location;

    /// <summary>Gets what each step needs after it ran: nothing, a reversal, duplicate removal, or a sort.</summary>
    public IReadOnlyList<XPathOrderRequirement> Requirements => _requirements;

    /// <inheritdoc />
    public bool IsDocumentOrdered => true;

    /// <inheritdoc />
    /// <exception cref="XPathException">
    /// The context item is absent (XPDY0002), an axis step finds an atomic value (XPTY0020), the leading slash finds one (XPTY0020, XPTY0004 under XPath 4.0), the root is not a
    /// document node (XPDY0050), a step before the last delivers an atomic value (XPTY0019, XPTY0004 under XPath 4.0), or the last step delivers nodes and
    /// atomic values (XPTY0018).
    /// </exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var limit = context.Limits.MaxSequenceSize;
        var current = new XdmItemList(limit, _location);
        if (_isDirect && StartsAtXNode(context))
        {
            var outer = _filtered ? context.Focus : default;
            try
            {
                Walk(context, ref current, _limit, _existence!, _filtered);
                return current.ToSequence();
            }
            finally
            {
                if (_filtered)
                {
                    context.RestoreFocus(outer);
                }

                current.Dispose();
            }
        }

        var next = new XdmItemList(limit, _location);
        try
        {
            EvaluateSteps(context, ref current, ref next, _limit);
            return current.ToSequence();
        }
        finally
        {
            current.Dispose();
            next.Dispose();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A path whose last step can stop early runs with a limit of one node and answers whether it found one, which is the effective boolean
    /// value of a sequence of nodes. The compile-time limit of the path is not touched. The result size limit is not checked against nodes the
    /// path no longer reads, as with <see cref="TryLimit"/>.
    /// </remarks>
    public override bool EvaluateBoolean(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Whether a node exists does not depend on order or duplicates, so a path that needs a sort for its nodes still stops at the first one.
        // A predicate that cannot select by position decides for each node alone, so the walk evaluates it per node and stops at the first node
        // that passes every predicate; the focus of a predicate is its node, at position one of one, which such a predicate never reads.
        if (_existence is not null && StartsAtXNode(context))
        {
            var found = default(XdmItemList);
            var outer = context.Focus;
            try
            {
                Walk(context, ref found, 1, _existence, false);
                return found.Count > 0;
            }
            finally
            {
                context.RestoreFocus(outer);
                found.Dispose();
            }
        }

        if (!_stopsAtFirst)
        {
            return base.EvaluateBoolean(context);
        }

        var limit = context.Limits.MaxSequenceSize;
        var current = new XdmItemList(limit, _location);
        var next = new XdmItemList(limit, _location);
        try
        {
            EvaluateSteps(context, ref current, ref next, 1);
            return current.Count > 0;
        }
        finally
        {
            current.Dispose();
            next.Dispose();
        }
    }

    /// <inheritdoc />
    public void EvaluateInto(XPathEvaluationContext context, ref XdmItemList results)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_isDirect && StartsAtXNode(context))
        {
            var outer = _filtered ? context.Focus : default;
            try
            {
                Walk(context, ref results, _limit, _existence!, _filtered);
            }
            finally
            {
                if (_filtered)
                {
                    context.RestoreFocus(outer);
                }
            }

            return;
        }

        var limit = context.Limits.MaxSequenceSize;
        var current = new XdmItemList(limit, _location);
        var next = new XdmItemList(limit, _location);
        try
        {
            EvaluateSteps(context, ref current, ref next, _limit);
            results.AddRange(current.Items);
        }
        finally
        {
            current.Dispose();
            next.Dispose();
        }
    }

    // Leaves the result in current; the caller disposes both lists. The limit applies to the last step only, as the field of the same name does.
    private void EvaluateSteps(XPathEvaluationContext context, ref XdmItemList current, ref XdmItemList next, int limit)
    {
        var index = 0;
        // Set when the order of a context value stays visible: the later steps cannot rely on the analysis, which started from one node.
        XPathOrderRequirement? later = null;
        if (Root == PathRoot.Relative)
        {
            if (context.Focus.Value is { } contextValue)
            {
                // XPath 4.0: the context value is a sequence (a pipeline operand, a focus function body), so the first step applies to each of its items.
                // The results of the items are concatenated, so they need a sort and a removal of duplicates, and no early stop, unless a later
                // step can show the order of the value, as for the left operand of a relative path.
                EvaluateOverContextValue(context, contextValue, ref current);
                var keeps = KeepsFirstOrder(_steps);
                later = keeps ? XPathOrderRequirement.Sort : null;
                limit = keeps ? 0 : limit;
                Finish(ref current, 0, keeps ? XPathOrderRequirement.None : XPathOrderRequirement.Sort);
                index = 1;
            }
            else
            {
                _steps[0].EvaluateFromContext(context, ref current, _steps.Length == 1 ? limit : 0);
                Finish(ref current, 0);
                index = 1;
            }
        }
        else
        {
            current.Add(GetRootItem(context));
        }

        for (; index < _steps.Length; index++)
        {
            _steps[index].EvaluateOver(context, current.Items, ref next, index == _steps.Length - 1 ? limit : 0);
            Finish(ref next, index, later);
            (current, next) = (next, current);
            next.Clear();
        }
    }

    private static AxisPathStep[]? CreateDirect(PathStep[] steps, XPathOrderRequirement[]? requirements)
    {
        if (steps.Length is 0 or > MaxDirectSteps)
        {
            return null;
        }

        for (var i = 0; i < steps.Length; i++)
        {
            if (
                steps[i] is not AxisPathStep step
                || (
                    requirements is null
                        ? !step.IsFilterable
                        : (!step.IsPlain && !IsFilteredLast(step, i, steps.Length))
                            || requirements[i] != XPathOrderRequirement.None
                )
            )
            {
                return null;
            }
        }

        // The lowering allocates the steps of a path of axis steps as an array of axis steps (array covariance), which is then its own direct walk.
        if (steps is AxisPathStep[] typed)
        {
            return typed;
        }

        var direct = new AxisPathStep[steps.Length];
        for (var i = 0; i < steps.Length; i++)
        {
            direct[i] = (AxisPathStep)steps[i];
        }

        return direct;
    }

    // The last step of a path may filter by one predicate that cannot select by position: the candidates of one input are tested in order, so
    // the first error is the one the list pipeline raises. An earlier step with a predicate, or several predicates, keep the list pipeline,
    // because the pipeline evaluates a predicate over all candidates before the next one starts.
    private static bool IsFilteredLast(AxisPathStep step, int index, int length) =>
        index == length - 1 && step.IsFilterable && step.Predicates.Count == 1;

    // Visits the nodes of the steps depth first and adds only those of the last step to the results. Every step keeps the order of its
    // axis and needs no sort or duplicate removal, so the nodes of step i + 1 for the nodes of step i, one after the other, are exactly
    // the nodes the list pipeline delivers. The limit counts the nodes this call adds.
    // With chargeInputs, every step charges one unit for each input node, as the list pipeline does for the walk of the axis; a path that filters
    // keeps the work it charged in the list pipeline, while a plain path keeps its lower charge.
    private void Walk(
        XPathEvaluationContext context,
        ref XdmItemList results,
        int limit,
        AxisPathStep[]? plain,
        bool chargeInputs
    )
    {
        var steps = plain!;
        XPathNode start;
        if (Root == PathRoot.Relative)
        {
            var item = context.ContextItem ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
            start = item.TryGetNode(out var node) ? node : throw XPathErrors.Exception(XPathErrorCodes.XPTY0020);
        }
        else
        {
            start = GetRoot(context, NotANode());
        }

        // Axes stay inside one tree, so one binding per step serves every node of the walk.
        var names = start.Tree!.Names;
        // The compiled predicates bind the node tests of their operands into one span; the starts are the offsets of each step in it.
        var operandCount = 0;
        for (var i = 0; i < steps.Length; i++)
        {
            operandCount += steps[i].Compiled?.OperandSteps ?? 0;
        }

        Span<XPathNodeMatcher> matchers = stackalloc XPathNodeMatcher[steps.Length];
        Span<XPathNodeMatcher> operands = stackalloc XPathNodeMatcher[operandCount];
        Span<int> counts = stackalloc int[steps.Length];
        Span<int> starts = stackalloc int[steps.Length + 1];
        var offset = 0;
        for (var i = 0; i < steps.Length; i++)
        {
            matchers[i] = steps[i].BindTest(names);
            starts[i] = offset;
            if (steps[i].Compiled is { } compiled)
            {
                compiled.Bind(names, operands.Slice(offset, compiled.OperandSteps));
                offset += compiled.OperandSteps;
            }
        }

        starts[steps.Length] = offset;
        var state = new WalkState(
            matchers,
            operands,
            starts,
            counts,
            chargeInputs,
            context.Limits.MaxSequenceSize,
            limit > 0 ? results.Count + limit : 0
        );
        _ = Walk(context, 0, start, ref state, ref results, steps);
    }

    private bool Walk(
        XPathEvaluationContext context,
        int index,
        in XPathNode node,
        ref WalkState state,
        ref XdmItemList results,
        AxisPathStep[] steps
    )
    {
        var last = index == steps.Length - 1;
        var step = steps[index];
        var filtered = step.Predicates.Count > 0;
        if (state.ChargeInputs)
        {
            context.Charge(1);
        }

        var iterator = new XPathAxisIterator(node, step.Axis, state.Matchers[index]);
        while (iterator.MoveNext())
        {
            context.Charge(1);
            if (
                filtered
                && !step.Admits(
                    context,
                    iterator.Current,
                    state.Operands.Slice(state.Starts[index], state.Starts[index + 1] - state.Starts[index])
                )
            )
            {
                continue;
            }

            if (!last)
            {
                // The list pipeline holds the nodes of a step in one list, which the sequence size limit bounds.
                if (++state.Counts[index] > state.SizeLimit)
                {
                    throw XPathLimitErrors.SequenceSize(state.SizeLimit, _location);
                }

                if (!Walk(context, index + 1, iterator.Current, ref state, ref results, steps))
                {
                    return false;
                }

                continue;
            }

            results.Add(XdmItem.FromNode(iterator.Current));
            if (state.Stop > 0 && results.Count >= state.Stop)
            {
                return false;
            }
        }

        return true;
    }

    private readonly ref struct WalkState(
        Span<XPathNodeMatcher> matchers,
        Span<XPathNodeMatcher> operands,
        Span<int> starts,
        Span<int> counts,
        bool chargeInputs,
        int sizeLimit,
        int stop
    )
    {
        public Span<XPathNodeMatcher> Matchers { get; } = matchers;

        // The bound node tests of the operands of the compiled predicates, the ones of a step from its start to the start of the next.
        public Span<XPathNodeMatcher> Operands { get; } = operands;

        public Span<int> Starts { get; } = starts;

        public bool ChargeInputs { get; } = chargeInputs;

        public Span<int> Counts { get; } = counts;

        public int SizeLimit { get; } = sizeLimit;

        public int Stop { get; } = stop;
    }

    // The properties start from one node: the context item, or the root.
    private static XPathOrderRequirement[][] CreateNoRequirements()
    {
        var arrays = new XPathOrderRequirement[9][];
        for (var i = 0; i < arrays.Length; i++)
        {
            arrays[i] = new XPathOrderRequirement[i];
        }

        return arrays;
    }

    private static XPathOrderRequirement[] Analyze(PathStep[] steps, bool relative)
    {
        // The array of the path is allocated at the first step that needs something; a path that needs nothing, the common case, shares
        // one immutable array per length.
        XPathOrderRequirement[]? requirements = null;
        var properties = XPathOrderAnalysis.SingleNode;
        for (var i = 0; i < steps.Length; i++)
        {
            var composed = steps[i].Compose(properties);
            if (i == 0 && relative && KeepsFirstOrder(steps))
            {
                properties = composed;
                continue;
            }

            var requirement = XPathOrderAnalysis.GetRequirement(composed);
            if (requirement != XPathOrderRequirement.None)
            {
                (requirements ??= new XPathOrderRequirement[steps.Length])[i] = requirement;
            }

            properties =
                requirement == XPathOrderRequirement.None
                    ? composed
                    : (composed & Kept) | XPathOrderProperties.Ordered | XPathOrderProperties.DuplicateFree;
        }

        return requirements
            ?? (
                steps.Length < NoRequirements.Length
                    ? NoRequirements[steps.Length]
                    : new XPathOrderRequirement[steps.Length]
            );
    }

    // The left operand of a relative path is an expression of its own, whose order and duplicates stay (XPath 3.1, 3.3): a later step that
    // is no axis step can show them, by an atomic result or by position(). Its nodes are brought into document order after that step.
    private static bool KeepsFirstOrder(PathStep[] steps)
    {
        if (steps[0] is not ExpressionPathStep)
        {
            return false;
        }

        for (var i = 1; i < steps.Length; i++)
        {
            if (!steps[i].DeliversNodesOnly)
            {
                return true;
            }
        }

        return false;
    }

    // The direct walk and the walk for a truth test read the rows of an XML tree: they start at an XNode. A context item that is no XNode takes the list pipeline,
    // which knows JNodes; an absent context item raises its error in either. A context value that is a sequence of other than one item takes the list pipeline too.
    private static bool StartsAtXNode(XPathEvaluationContext context) =>
        context.Focus.Value is null && (context.ContextItem is not { } item || item.IsNode);

    // A context value is never a singleton (a single item is the context item), so the span is always available.
    private void EvaluateOverContextValue(
        XPathEvaluationContext context,
        XdmSequence contextValue,
        ref XdmItemList results
    )
    {
        _ = contextValue.TryGetSpan(out var items);
        _steps[0].EvaluateOver(context, items, ref results, 0);
    }

    // The start of an absolute path: the root of the tree of an XNode, which has to be a document node; of a JNode, the root of its tree; of a map or an array,
    // a new root (XPath 4.0: fn:root(.) treat as (document-node() | jnode()), where a map or an array is first converted by fn:jtree).
    private XdmItem GetRootItem(XPathEvaluationContext context)
    {
        var item = context.ContextItem ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
        if (item.IsNode)
        {
            return XdmItem.FromNode(GetRoot(context, NotANode()));
        }

        return JNodePaths.TryGetOrigin(item, _implicitJTree, out var origin)
            ? JNodePaths.ToItem(JNodeAxisWalker.Root(origin))
            : throw XPathErrors.Exception(NotANode());
    }

    // XPath 4.0 raises XPTY0004 where the leading slash meets an item that is neither a node, a map nor an array (absolute path
    // expressions: "Otherwise, a type error is raised"); the versions before it raise XPTY0020. The lowering sets the flag under V40 only.
    private XPathErrorCode NotANode() => _implicitJTree ? XPathErrorCodes.XPTY0004 : XPathErrorCodes.XPTY0020;

    // fn:root(.) treat as document-node() (XPath 2.0, 3.2, leading slash).
    private static XPathNode GetRoot(XPathEvaluationContext context, XPathErrorCode notANode)
    {
        var item = context.ContextItem ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
        if (!item.TryGetNode(out var root))
        {
            throw XPathErrors.Exception(notANode);
        }

        for (var parent = root.Parent(); !parent.IsEmpty(); parent = root.Parent())
        {
            root = parent;
        }

        return root.Kind == XdmNodeKind.Document ? root : throw XPathErrors.Exception(XPathErrorCodes.XPDY0050);
    }

    // The type rule of E1/E2: all nodes, or all atomic values in the last step.
    private void Finish(ref XdmItemList results, int index, XPathOrderRequirement? requirement = null)
    {
        var required = requirement ?? _requirements[index];
        if (_steps[index].DeliversNodesOnly)
        {
            Normalize(ref results, required);
            return;
        }

        if (_implicitJTree && index != _steps.Length - 1)
        {
            ConvertMapsAndArrays(ref results);
        }

        var items = results.Items;
        var nodes = 0;
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].IsGNode)
            {
                nodes++;
            }
        }

        if (nodes == items.Length)
        {
            Normalize(ref results, required);
        }
        else if (index != _steps.Length - 1)
        {
            // XPath 4.0 has no code of its own for this: it is the general type error.
            throw XPathErrors.Exception(_implicitJTree ? XPathErrorCodes.XPTY0004 : XPathErrorCodes.XPTY0019);
        }
        else if (nodes > 0)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0018);
        }
    }

    // The maps and arrays of a step before the last are converted to roots, as by fn:jtree; a root has its own identity each time.
    private static void ConvertMapsAndArrays(ref XdmItemList results)
    {
        var span = results.AsSpan();
        for (var i = 0; i < span.Length; i++)
        {
            if (!span[i].IsGNode && JNodePaths.TryGetOrigin(span[i], true, out var root))
            {
                span[i] = JNodePaths.ToItem(root);
            }
        }
    }

    private static void Normalize(ref XdmItemList results, XPathOrderRequirement requirement)
    {
        if (requirement == XPathOrderRequirement.None || results.Count < 2)
        {
            return;
        }

        // JNodes order by their own rules, and a list of both kinds puts the XNodes first.
        if (GNodeOrder.HasJNode(results.Items))
        {
            var sorted = GNodeOrder.SortDistinct(results.Items);
            results.Clear();
            for (var i = 0; i < sorted.Count; i++)
            {
                results.Add(sorted[i]);
            }

            return;
        }

        var source = results.GetNodeSource();
        var buffer = XPathDocumentOrder.Normalize(ref source, requirement, null);
        try
        {
            results.Clear();
            foreach (var node in buffer.Nodes)
            {
                results.Add(XdmItem.FromNode(node));
            }
        }
        finally
        {
            buffer.Dispose();
        }
    }
}
