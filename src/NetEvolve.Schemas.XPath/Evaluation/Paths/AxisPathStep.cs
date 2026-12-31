namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An axis step with its node test and predicates (XPath 2.0, 3.2.1 and 3.2.2): for each context node it walks the axis, keeps the
/// nodes that pass the node test, and applies the predicates in the order the axis delivers, which is reverse document order for a
/// reverse axis.
/// </summary>
/// <remarks>
/// The name test is bound to the name table of each tree once per evaluation of the step, not once per node. Limitation: the type
/// name of <c>element(N, T)</c> and <c>attribute(N, T)</c> is checked against the annotation slot, which stays untyped until
/// schema-aware processing exists (#52).
/// </remarks>
internal class AxisPathStep : PathStep
{
    // The node test is kept as its parts, and the axis and the kind as bytes, so the step is one 64-byte object with no nested struct: a
    // compilation allocates one step for each step of each path.
    private readonly string? _testLocal;
    private readonly string? _testNamespace;
    private readonly byte _axis;
    private readonly byte _testKind;
    private readonly bool _testRequiresDocumentElement;
    private readonly XPathNameForm _testNameForm;
    private readonly bool _testImplicitXml;
    private bool _implicitJTree;
    private bool _numericSequences;

    // Either the 40-byte matcher of element(N, T), attribute(N, T), and schema tests behind a reference (a StrongBox), or the filter of an
    // XPath 4.0 union or dynamic node test (a StepNodeFilter), or null: a step has at most one of them, and name and kind tests have none.
    private object? _special;
    private readonly ExecutableNode[] _predicates;

    // Symbols the names had in the last table seen: only guesses, checked against the table on each bind.
    private int _localHint;
    private int _namespaceHint;

    /// <summary>Initializes a new instance of the <see cref="AxisPathStep"/> class.</summary>
    /// <param name="axis">The axis.</param>
    /// <param name="test">The node test; <c>node()</c> when <paramref name="typed"/> does the matching.</param>
    /// <param name="typed">The matcher of a kind test that carries a type name, <see langword="null"/> for none.</param>
    /// <param name="predicates">The predicates.</param>
    public AxisPathStep(Axis axis, XPathNodeTest test, ItemTypeMatcher? typed, ExecutableNode[] predicates)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)axis, (int)Axis.Child, nameof(axis));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)axis, (int)Axis.Item, nameof(axis));
        ArgumentNullException.ThrowIfNull(predicates);

        _axis = (byte)axis;
        test.Deconstruct(
            out var kind,
            out _testLocal,
            out _testNamespace,
            out _testRequiresDocumentElement,
            out _testNameForm
        );
        _testKind = (byte)kind;
        _testImplicitXml = test.HasImplicitXml();
        _special = typed.HasValue ? new StrongBox<ItemTypeMatcher>(typed.GetValueOrDefault()) : null;
        _predicates = predicates;
    }

    /// <summary>Creates a step, the compiled kind when its only predicate has a shape that needs no focus and no sequences.</summary>
    /// <param name="axis">The axis.</param>
    /// <param name="test">The node test; <c>node()</c> when <paramref name="typed"/> does the matching.</param>
    /// <param name="typed">The matcher of a kind test that carries a type name, <see langword="null"/> for none.</param>
    /// <param name="predicates">The predicates.</param>
    /// <returns>The step.</returns>
    public static AxisPathStep Create(
        Axis axis,
        XPathNodeTest test,
        ItemTypeMatcher? typed,
        ExecutableNode[] predicates
    ) =>
        typed is null && predicates.Length == 1
            ? NodeTextPredicate.TryCreate(predicates[0]) is { } compiled
                ? new CompiledAxisPathStep(axis, test, predicates, compiled)
                : LogicalNodePredicate.TryCreate(predicates[0]) is { } logical
                    ? new LogicalAxisPathStep(axis, test, predicates, logical)
                    : new AxisPathStep(axis, test, typed, predicates)
            : new AxisPathStep(axis, test, typed, predicates);

    /// <summary>Gets the compiled form of the only predicate of the step, <see langword="null"/> for a step without one.</summary>
    /// <remarks>Only <see cref="CompiledAxisPathStep"/> and <see cref="LogicalAxisPathStep"/> have one, so a step without it pays nothing.</remarks>
    public virtual CompiledNodePredicate? Compiled => null;

    /// <summary>Lets a map or an array that the step finds as an item of its context value become the root of a new tree of JNodes, as by <c>fn:jtree</c> (XPath 4.0, axis steps); the lowering calls it under V40.</summary>
    /// <returns>The step.</returns>
    /// <remarks>A method and not a property: the characterization of the lowered trees renders the properties of the nodes, and this is not part of what a step means before XPath 4.0.</remarks>
    public AxisPathStep WithImplicitJTree()
    {
        _implicitJTree = true;
        return this;
    }

    /// <summary>Gets a value indicating whether no predicate can select by position, see <see cref="NonPositionalPredicates"/>; set by the lowering.</summary>
    /// <remarks>Such a predicate decides for each node alone, so a truth test may evaluate it node by node and stop at the first node that passes.</remarks>
    public bool NonPositional { get; set; }

    /// <summary>Lets a predicate that yields a sequence of numbers select the items at those positions (XPath 4.0); the lowering calls it under V40.</summary>
    /// <returns>The step.</returns>
    /// <remarks>
    /// A method and not a property, like <see cref="WithImplicitJTree"/>: the characterization of the lowered trees renders the properties of the nodes.
    /// Without it, such a predicate has no effective boolean value (FORG0006), as before XPath 4.0.
    /// </remarks>
    public AxisPathStep WithNumericSequences()
    {
        _numericSequences = true;
        return this;
    }

    /// <summary>Gets or sets the filter of an XPath 4.0 union or dynamic node test, <see langword="null"/> for a plain node test; set by the lowering, which then makes <see cref="Test"/> <c>node()</c>.</summary>
    /// <remarks>The filter decides before the predicates count positions, like the node test.</remarks>
    /// <exception cref="InvalidOperationException">A filter is set on a step that has a type name to check; the lowering never does.</exception>
    public StepNodeFilter? NodeFilter
    {
        get => _special as StepNodeFilter;
        set
        {
            if (_special is StrongBox<ItemTypeMatcher> && value is not null)
            {
                throw new InvalidOperationException("A step with a type name has no node filter.");
            }

            _special = value ?? (_special is StepNodeFilter ? null : _special);
        }
    }

    /// <summary>Gets a value indicating whether a truth test may run the step node by node: no type name, no cutoff, and no predicate that can select by position.</summary>
    public bool IsFilterable => _special is null && Cutoff is null && (_predicates.Length == 0 || NonPositional);

    /// <summary>Determines whether a node passes every predicate of a filterable step.</summary>
    /// <param name="context">The evaluation context; the caller enters the focus of the node and restores the previous one.</param>
    /// <exception cref="XPathException">A predicate raises an error.</exception>
    public bool Admits(XPathEvaluationContext context)
    {
        for (var p = 0; p < _predicates.Length; p++)
        {
            context.Charge(1);
            if (!_predicates[p].EvaluateBoolean(context))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Determines whether a candidate node passes every predicate of a filterable step, entering the focus only when a predicate needs it.</summary>
    /// <param name="context">The evaluation context; the caller restores the focus it had before the first candidate.</param>
    /// <param name="candidate">The candidate node.</param>
    /// <param name="matchers">The node tests of the operand of the compiled predicate, bound to the tree of the candidate; unused without a compiled predicate.</param>
    /// <exception cref="XPathException">A predicate raises an error.</exception>
    public virtual bool Admits(
        XPathEvaluationContext context,
        in XPathNode candidate,
        ReadOnlySpan<XPathNodeMatcher> matchers
    )
    {
        _ = context.EnterFocus(XdmItem.FromNode(candidate), 1, 1);
        return Admits(context);
    }

    /// <summary>Gets the predicates that are evaluated per item, after the cutoff.</summary>
    public IReadOnlyList<ExecutableNode> Predicates => _predicates;

    /// <summary>Gets the predicates as the array of the step, for the optimization stage, which reads it and never changes it.</summary>
    internal ExecutableNode[] PredicateArray => _predicates;

    /// <summary>Gets the positional predicate that was split off the front of the predicates, <see langword="null"/> for none.</summary>
    /// <remarks>Only <see cref="CutoffAxisPathStep"/> has one, so a step without a cutoff pays nothing for it.</remarks>
    public virtual PositionalCutoff? Cutoff => null;

    /// <summary>Creates the same step with other predicates and a cutoff.</summary>
    /// <param name="predicates">The predicates that are evaluated per item.</param>
    /// <param name="cutoff">The positional predicate that applies before them, <see langword="null"/> for none.</param>
    /// <returns>The step.</returns>
    public AxisPathStep With(ExecutableNode[] predicates, PositionalCutoff? cutoff)
    {
        var step = cutoff is { } value
            ? new CutoffAxisPathStep(Axis, Test, GetTyped(), predicates, value)
            : Create(Axis, Test, GetTyped(), predicates);
        step.NodeFilter = NodeFilter;
        step._implicitJTree = _implicitJTree;
        step._numericSequences = _numericSequences;
        return step;
    }

    /// <summary>Gets the axis.</summary>
    public Axis Axis => (Axis)_axis;

    /// <summary>Binds the node test of the step to the name table of a tree, resolving its names to handles.</summary>
    /// <param name="names">The name table of the tree.</param>
    /// <returns>The matcher.</returns>
    internal XPathNodeMatcher BindTest(XmlNameTable names) =>
        XPathNodeTest.Bind(
            (XPathNodeTestKind)_testKind,
            _testLocal,
            _testNamespace,
            _testRequiresDocumentElement,
            names,
            _testImplicitXml
        );

    // The matcher of the type name of the step, null for a step without one.
    private ItemTypeMatcher? GetTyped() => (_special as StrongBox<ItemTypeMatcher>)?.Value;

    /// <summary>Gets the node test.</summary>
    public XPathNodeTest Test =>
        XPathNodeTest
            .FromParts(
                (XPathNodeTestKind)_testKind,
                _testLocal,
                _testNamespace,
                _testRequiresDocumentElement,
                _testNameForm
            )
            .WithImplicitXml(_testImplicitXml);

    /// <summary>Gets a value indicating whether the step is a plain axis and node test: no predicate, no cutoff, and no type name to check.</summary>
    public bool IsPlain => _predicates.Length == 0 && _special is null && Cutoff is null;

    /// <inheritdoc />
    public override bool DeliversNodesOnly => true;

    /// <inheritdoc />
    public override bool CanLimit => _predicates.Length == 0 && Cutoff is null;

    /// <inheritdoc />
    public override void EvaluateFromContext(XPathEvaluationContext context, ref XdmItemList results) =>
        EvaluateFromContext(context, ref results, 0);

    /// <inheritdoc />
    public override void EvaluateFromContext(XPathEvaluationContext context, ref XdmItemList results, int limit)
    {
        ArgumentNullException.ThrowIfNull(context);

        var item = context.ContextItem ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
        var state = new BindingState { Run = NodeFilter?.Begin(context) };
        var delivered = default(XdmItemList);
        try
        {
            Process(context, item, ref state, ref delivered, ref results, limit);
        }
        finally
        {
            delivered.Dispose();
        }
    }

    /// <inheritdoc />
    public override void EvaluateOver(
        XPathEvaluationContext context,
        ReadOnlySpan<XdmItem> inputs,
        ref XdmItemList results
    ) => EvaluateOver(context, inputs, ref results, 0);

    /// <inheritdoc />
    public override void EvaluateOver(
        XPathEvaluationContext context,
        ReadOnlySpan<XdmItem> inputs,
        ref XdmItemList results,
        int limit
    )
    {
        ArgumentNullException.ThrowIfNull(context);

        var state = new BindingState { Run = NodeFilter?.Begin(context) };
        var delivered = default(XdmItemList);
        try
        {
            for (var i = 0; i < inputs.Length; i++)
            {
                Process(context, inputs[i], ref state, ref delivered, ref results, limit);
                if (limit > 0 && results.Count >= limit)
                {
                    break;
                }
            }
        }
        finally
        {
            delivered.Dispose();
        }
    }

    /// <inheritdoc />
    public override XPathOrderProperties Compose(XPathOrderProperties input) => XPathOrderAnalysis.Step(input, Axis);

    private void Process(
        XPathEvaluationContext context,
        in XdmItem input,
        ref BindingState state,
        ref XdmItemList delivered,
        ref XdmItemList results,
        int limit
    )
    {
        if (!input.TryGetNode(out var node))
        {
            if (JNodePaths.TryGetOrigin(input, _implicitJTree, out var origin))
            {
                ProcessJNode(context, origin, ref state, ref delivered, ref results, limit);
                return;
            }

            // XPath 4.0 raises XPTY0004 for an axis step on an item that is neither a node, a map nor an array; earlier versions XPTY0020.
            throw XPathErrors.Exception(_implicitJTree ? XPathErrorCodes.XPTY0004 : XPathErrorCodes.XPTY0020);
        }

        var tree = node.Tree;
        if (!ReferenceEquals(tree, state.Tree))
        {
            state.Tree = tree;
            state.Matcher = Test.Bind(tree!.Names, ref _localHint, ref _namespaceHint);
        }

        // A step without predicates and cutoff delivers straight into the results; the others collect, filter, and copy.
        var cutoff = Cutoff;
        var direct = cutoff is null && _predicates.Length == 0;
        ref var target = ref direct ? ref results : ref delivered;

        // The walk stops once the cutoff or the limit has what it needs; the limit applies to a step without predicates only.
        var stop =
            cutoff is { } budgeted ? budgeted.Budget
            : limit <= 0 ? 0
            : direct ? limit
            : limit - results.Count;
        if (!direct)
        {
            delivered.Clear();
        }

        // The walk is charged in batches of 1,024 nodes, so one large step can still hit the budget or the cancellation token.
        var visited = 1L;
        var charged = 0L;
        var typed = _special as StrongBox<ItemTypeMatcher>;
        var iterator = new XPathAxisIterator(node, Axis, state.Matcher);
        while (iterator.MoveNext())
        {
            if (++visited - charged >= 1024)
            {
                context.Charge(visited - charged);
                charged = visited;
            }

            var current = XdmItem.FromNode(iterator.Current);
            if (
                (
                    typed is null
                    || typed.Value.Matches(current, context.Annotations, ref state.TypedTree, ref state.TypedMatcher)
                ) && (state.Run is null || state.Run.Matches(context, current))
            )
            {
                target.Add(current);
                if (stop > 0 && target.Count >= stop)
                {
                    break;
                }
            }
        }

        context.Charge(visited - charged);
        if (direct)
        {
            return;
        }

        cutoff?.Apply(ref delivered);
        if (_predicates.Length > 0)
        {
            PredicateFilter.Apply(context, _predicates, ref delivered, _numericSequences);
        }

        results.AddRange(delivered.Items);
    }

    // The walk of the axis from a JNode: the node test is the key selector, the filter and the type name decide as for XNodes, and the
    // cutoff and the predicates count positions in the order of the axis.
    private void ProcessJNode(
        XPathEvaluationContext context,
        XdmJNode origin,
        ref BindingState state,
        ref XdmItemList delivered,
        ref XdmItemList results,
        int limit
    )
    {
        var test = Test;
        var cutoff = Cutoff;
        var direct = cutoff is null && _predicates.Length == 0;
        ref var target = ref direct ? ref results : ref delivered;
        var stop =
            cutoff is { } budgeted ? budgeted.Budget
            : limit <= 0 ? 0
            : direct ? limit
            : limit - results.Count;
        if (!direct)
        {
            delivered.Clear();
        }

        var typed = _special as StrongBox<ItemTypeMatcher>;
        context.Charge(1);
        foreach (var candidate in JNodeAxisWalker.Walk(origin, Axis))
        {
            context.Charge(1);
            if (!JNodeStepTest.Matches(in test, candidate))
            {
                continue;
            }

            var current = XdmItem.FromJNode(new XPathJNode(candidate));
            if (
                (
                    typed is null
                    || typed.Value.Matches(current, context.Annotations, ref state.TypedTree, ref state.TypedMatcher)
                ) && (state.Run is null || state.Run.Matches(context, current))
            )
            {
                target.Add(current);
                if (stop > 0 && target.Count >= stop)
                {
                    break;
                }
            }
        }

        if (direct)
        {
            return;
        }

        cutoff?.Apply(ref delivered);
        if (_predicates.Length > 0)
        {
            PredicateFilter.Apply(context, _predicates, ref delivered, _numericSequences);
        }

        results.AddRange(delivered.Items);
    }

    // The tree the matchers are bound for; a step over nodes of one tree binds once.
    private struct BindingState
    {
        public XmlTree? Tree;
        public XPathNodeMatcher Matcher;
        public XmlTree? TypedTree;
        public XPathNodeMatcher TypedMatcher;
        public StepFilterRun? Run;
    }
}
