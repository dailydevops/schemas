namespace NetEvolve.Schemas.XPath.Evaluation.Comparison;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a node comparison (XPath 2.0, 3.5.3): an empty operand gives the empty sequence, each operand must
/// otherwise be a single node (XPTY0004), and the result tests the identity of the two nodes (<see langword="is"/>) or their order in document
/// order (<c>&lt;&lt;</c> and <c>&gt;&gt;</c>). The operands are not atomized.
/// </summary>
/// <remarks>Nodes of two trees order by a stable property of the tree, as the data model requires. Allocates nothing.</remarks>
internal sealed class NodeComparisonNode : ExecutableNode
{
    private readonly ComparisonOperator _operator;
    private readonly ExecutableNode _left;
    private readonly ExecutableNode _right;

    /// <summary>Initializes a new instance of the <see cref="NodeComparisonNode"/> class.</summary>
    /// <param name="operator">The operator, one of is, is-not, &lt;&lt;, precedes-or-is, &gt;&gt;, and follows-or-is.</param>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="operator"/> is not a node comparison operator.</exception>
    public NodeComparisonNode(ComparisonOperator @operator, ExecutableNode left, ExecutableNode right)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)@operator, (int)ComparisonOperator.NodeIs, nameof(@operator));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            (int)@operator,
            (int)ComparisonOperator.NodeFollowsOrIs,
            nameof(@operator)
        );
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        _operator = @operator;
        _left = left;
        _right = right;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">An operand is not a single node (XPTY0004).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var left = _left.Evaluate(context);
        var right = _right.Evaluate(context);
        if (left.IsEmpty || right.IsEmpty)
        {
            return XdmSequence.Empty;
        }

        if (left.Count == 1 && right.Count == 1 && (left[0].IsJNode || right[0].IsJNode))
        {
            return CompareGNodes(left[0], right[0]);
        }

        var first = SingleNode(left);
        var second = SingleNode(right);
        var result = _operator switch
        {
            ComparisonOperator.NodeIs => first.IsSameNode(second),
            ComparisonOperator.NodeIsNot => !first.IsSameNode(second),
            ComparisonOperator.NodePrecedes => first.CompareDocumentOrder(second) < 0,
            ComparisonOperator.NodePrecedesOrIs => first.CompareDocumentOrder(second) <= 0,
            ComparisonOperator.NodeFollowsOrIs => first.CompareDocumentOrder(second) >= 0,
            _ => first.CompareDocumentOrder(second) > 0,
        };
        return XdmSequence.Create(XdmItem.FromBoolean(result));
    }

    // A JNode is compared with a JNode (identity and order of the tree) or with an XNode (never the same, XNodes first).
    private XdmSequence CompareGNodes(in XdmItem first, in XdmItem second)
    {
        if (!first.IsGNode || !second.IsGNode)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var order = GNodeOrder.Compare(in first, in second);
        var result = _operator switch
        {
            ComparisonOperator.NodeIs => order == 0,
            ComparisonOperator.NodeIsNot => order != 0,
            ComparisonOperator.NodePrecedes => order < 0,
            ComparisonOperator.NodePrecedesOrIs => order <= 0,
            ComparisonOperator.NodeFollowsOrIs => order >= 0,
            _ => order > 0,
        };
        return XdmSequence.Create(XdmItem.FromBoolean(result));
    }

    private static XPathNode SingleNode(in XdmSequence operand) =>
        operand.Count == 1 && operand[0].TryGetNode(out var node)
            ? node
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
}
