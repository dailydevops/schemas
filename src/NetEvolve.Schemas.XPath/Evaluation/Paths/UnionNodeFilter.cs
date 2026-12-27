namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>An XPath 4.0 union node test: a node passes when any operand test accepts it.</summary>
internal sealed class UnionNodeFilter : StepNodeFilter
{
    private readonly XPathNodeTest[] _tests;
    private readonly ItemTypeMatcher?[] _typed;

    /// <summary>Initializes a new instance of the <see cref="UnionNodeFilter"/> class.</summary>
    /// <param name="tests">The operand tests; the one at an index is ignored when <paramref name="typed"/> has a matcher there.</param>
    /// <param name="typed">The matchers of the operands that carry a type name or name a schema declaration, <see langword="null"/> at the other indices.</param>
    public UnionNodeFilter(XPathNodeTest[] tests, ItemTypeMatcher?[] typed)
    {
        ArgumentNullException.ThrowIfNull(tests);
        ArgumentNullException.ThrowIfNull(typed);

        _tests = tests;
        _typed = typed;
    }

    /// <inheritdoc />
    public override StepFilterRun Begin(XPathEvaluationContext context) => new Run(_tests, _typed);

    private sealed class Run(XPathNodeTest[] tests, ItemTypeMatcher?[] typed) : StepFilterRun
    {
        private readonly XPathNodeMatcher[] _matchers = new XPathNodeMatcher[tests.Length];
        private readonly XmlTree?[] _typedTrees = new XmlTree?[tests.Length];
        private readonly XPathNodeMatcher[] _typedMatchers = new XPathNodeMatcher[tests.Length];
        private XmlTree? _tree;

        public override bool Matches(XPathEvaluationContext context, in XdmItem candidate)
        {
            // A JNode passes when the key selector or the type of an operand accepts it.
            if (candidate.TryGetJNode(out var jnode))
            {
                for (var i = 0; i < tests.Length; i++)
                {
                    if (
                        typed[i] is { } jnodeMatcher
                            ? jnodeMatcher.Matches(
                                candidate,
                                context.Annotations,
                                ref _typedTrees[i],
                                ref _typedMatchers[i]
                            )
                            : JNodeStepTest.Matches(in tests[i], jnode.Node)
                    )
                    {
                        return true;
                    }
                }

                return false;
            }

            if (!candidate.TryGetNode(out var node))
            {
                return false;
            }

            if (!ReferenceEquals(node.Tree, _tree))
            {
                _tree = node.Tree;
                for (var i = 0; i < tests.Length; i++)
                {
                    _matchers[i] = typed[i] is null ? tests[i].Bind(_tree!.Names) : default;
                }
            }

            for (var i = 0; i < tests.Length; i++)
            {
                if (typed[i] is { } matcher)
                {
                    if (matcher.Matches(candidate, context.Annotations, ref _typedTrees[i], ref _typedMatchers[i]))
                    {
                        return true;
                    }
                }
                else if (_matchers[i].Matches(in node))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
