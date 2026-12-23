namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// A compiled predicate that combines the forms of <see cref="NodeTextPredicate"/> by <see langword="and"/>, <see langword="or"/>, and
/// <see langword="not"/> (#999): <c>[A = 'x' and not(B)]</c> stays compiled, so no focus, no result sequence, and no operand sequence is built
/// for any of its parts.
/// </summary>
/// <remarks>
/// <para>
/// The work and the errors are those of the generic nodes. <see cref="LogicalNode"/> charges nothing itself and evaluates the first operand
/// first, so the second is not evaluated, and none of its errors raised, when the first decides; the call of <see langword="not"/> charges one unit
/// before its argument is evaluated; every other part charges what its <see cref="NodeTextPredicate"/> does.
/// </para>
/// <para>
/// The answer to whether the compiled form applies is given once, before anything is charged: a comparison needs the untyped annotation
/// source and a tree of the document model, a comparison with the candidate itself needs a candidate that has a string value, and
/// <see langword="not"/> of a path needs the untyped annotation source, because the call reads the path into a list only then. A part that would
/// decline after the first part had charged work could not hand the evaluation back to the generic nodes. The argument of <see langword="not"/> that
/// is a path must stop at its first node, as the early exit of the optimizer arranges, and must need no sort and no reversal, because then
/// the call walks it as the test for a node does; every other path keeps the generic form of the whole predicate. A predicate with more than
/// <see cref="MaxLeaves"/> parts or <see cref="MaxOperandSteps"/> operand steps in all keeps the generic form too: the path walk keeps one
/// bound node test for each operand step on the stack.
/// </para>
/// </remarks>
internal sealed class LogicalNodePredicate : CompiledNodePredicate
{
    // A predicate with more parts or more steps keeps the generic form; the walk binds every operand step into one stack span.
    private const int MaxLeaves = 16;
    private const int MaxOperandSteps = 32;

    private readonly Term _root;
    private readonly Term[] _leaves;
    private readonly int _operandSteps;
    private readonly bool _needsValues;
    private readonly bool _needsKind;
    private readonly bool _needsUntyped;

    private LogicalNodePredicate(
        Term root,
        Term[] leaves,
        int operandSteps,
        bool needsValues,
        bool needsKind,
        bool needsUntyped
    )
    {
        _root = root;
        _leaves = leaves;
        _operandSteps = operandSteps;
        _needsValues = needsValues;
        _needsKind = needsKind;
        _needsUntyped = needsUntyped;
    }

    /// <inheritdoc />
    public override int OperandSteps => _operandSteps;

    /// <summary>Recognizes the shape.</summary>
    /// <param name="predicate">The lowered predicate.</param>
    /// <returns>The compiled predicate, <see langword="null"/> for any other predicate.</returns>
    public static LogicalNodePredicate? TryCreate(ExecutableNode predicate)
    {
        if (predicate is not LogicalNode && !BuiltInCall.Is(predicate, "not", 1))
        {
            return null;
        }

        var state = new BuildState();
        if (Build(predicate, ref state) is not { } root)
        {
            return null;
        }

        return new LogicalNodePredicate(
            root,
            state.Leaves.ToArray(),
            state.Steps,
            state.NeedsValues,
            state.NeedsKind,
            state.NeedsUntyped
        );
    }

    /// <inheritdoc />
    public override void Bind(XmlNameTable names, Span<XPathNodeMatcher> matchers)
    {
        foreach (var leaf in _leaves)
        {
            leaf.Leaf!.Bind(names, matchers.Slice(leaf.Offset, leaf.Leaf.OperandSteps));
        }
    }

    /// <summary>Decides the predicate for a candidate node.</summary>
    /// <param name="context">The evaluation context; its focus is neither read nor changed.</param>
    /// <param name="candidate">The candidate node.</param>
    /// <param name="matchers">The node tests of all operands, bound to the tree of the candidate by <see cref="Bind"/>.</param>
    /// <param name="holds">The truth of the predicate when the method returns <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when the evaluation needs the predicate node, with nothing charged.</returns>
    /// <exception cref="XPathException">A part raises an error.</exception>
    public bool TryAdmits(
        XPathEvaluationContext context,
        in XPathNode candidate,
        ReadOnlySpan<XPathNodeMatcher> matchers,
        out bool holds
    )
    {
        holds = false;
        if ((_needsValues || _needsUntyped) && !ReferenceEquals(context.Annotations, UntypedAnnotationSource.Instance))
        {
            return false;
        }

        if (_needsValues && candidate.Node.Tree is not XmlDocumentTree)
        {
            return false;
        }

        if (
            _needsKind
            && candidate.Kind
                is not (XdmNodeKind.Document or XdmNodeKind.Element or XdmNodeKind.Attribute or XdmNodeKind.Text)
        )
        {
            return false;
        }

        holds = Decide(_root, context, candidate, matchers);
        return true;
    }

    private static bool Decide(
        Term term,
        XPathEvaluationContext context,
        in XPathNode candidate,
        ReadOnlySpan<XPathNodeMatcher> matchers
    )
    {
        switch (term.Kind)
        {
            case TermKind.Not:
                // The call of fn:not charges one unit before its argument is evaluated.
                context.Charge(1);
                return !Decide(term.Left!, context, candidate, matchers);
            case TermKind.Leaf:
                var leaf = term.Leaf!;
                return leaf.TryAdmits(context, candidate, matchers.Slice(term.Offset, leaf.OperandSteps), out var holds)
                    ? holds
                    : throw new InvalidOperationException(
                        "A part of a compiled predicate declined after the answer was given."
                    );
            default:
                // The first operand decides alone when it is the value that settles the result: true for or, false for and.
                var decisive = term.Kind == TermKind.Or;
                return Decide(term.Left!, context, candidate, matchers) == decisive
                    ? decisive
                    : Decide(term.Right!, context, candidate, matchers);
        }
    }

    private static Term? Build(ExecutableNode node, ref BuildState state)
    {
        if (node is LogicalNode logical)
        {
            if (Build(logical.Left, ref state) is not { } left || Build(logical.Right, ref state) is not { } right)
            {
                return null;
            }

            return new Term(logical.IsAnd ? TermKind.And : TermKind.Or, left, right, null, 0);
        }

        if (BuiltInCall.Is(node, "not", 1))
        {
            var argument = ((CallNode)node).Arguments[0];
            if (argument is PathNode path)
            {
                // The call walks a path into a list; only a path that stops at its first node and needs no order is the test for a node.
                if (path.Limit != 1 || !NeedsNoOrder(path) || AddLeaf(argument, ref state) is not { } leaf)
                {
                    return null;
                }

                state.NeedsUntyped = true;
                return new Term(TermKind.Not, leaf, null, null, 0);
            }

            return Build(argument, ref state) is { } inner ? new Term(TermKind.Not, inner, null, null, 0) : null;
        }

        return AddLeaf(node, ref state);
    }

    private static Term? AddLeaf(ExecutableNode node, ref BuildState state)
    {
        if (NodeTextPredicate.TryCreate(node) is not { } leaf)
        {
            return null;
        }

        var steps = leaf.OperandSteps;
        if (state.Leaves.Count >= MaxLeaves || state.Steps + steps > MaxOperandSteps)
        {
            return null;
        }

        if (leaf.IsExistence)
        {
            // A test for a node reads no value.
        }
        else
        {
            state.NeedsValues = true;
            state.NeedsKind |= leaf.IsContextItem;
        }

        var term = new Term(TermKind.Leaf, null, null, leaf, state.Steps);
        state.Steps += steps;
        state.Leaves.Add(term);
        return term;
    }

    private static bool NeedsNoOrder(PathNode path)
    {
        for (var i = 0; i < path.Requirements.Count; i++)
        {
            if (path.Requirements[i] != XPathOrderRequirement.None)
            {
                return false;
            }
        }

        return true;
    }

    private enum TermKind : byte
    {
        Leaf,
        And,
        Or,
        Not,
    }

    private sealed class Term(TermKind kind, Term? left, Term? right, NodeTextPredicate? leaf, int offset)
    {
        public TermKind Kind { get; } = kind;

        public Term? Left { get; } = left;

        public Term? Right { get; } = right;

        public NodeTextPredicate? Leaf { get; } = leaf;

        // The start of the bound node tests of the leaf in the span of the predicate.
        public int Offset { get; } = offset;
    }

    private struct BuildState
    {
        public BuildState() { }

        public List<Term> Leaves { get; } = [];

        public int Steps;
        public bool NeedsValues;
        public bool NeedsKind;
        public bool NeedsUntyped;
    }
}
