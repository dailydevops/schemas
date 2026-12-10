namespace NetEvolve.Schemas.XPath.Evaluation.Comparison;

using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a value comparison (XPath 2.0, 3.5.1): the operands are atomized; an empty operand gives the empty
/// sequence, more than one item is XPTY0004, <c>xs:untypedAtomic</c> is cast to <c>xs:string</c>, and the implementation that the
/// operator table holds for the operand types gives the boolean result. A pair of types without an entry is XPTY0004.
/// </summary>
/// <remarks>Dynamic errors carry no location, as the error model defines for run time.</remarks>
internal sealed class ValueComparisonNode : ExecutableNode
{
    private readonly ComparisonRelation _relation;
    private readonly ExecutableNode _left;
    private readonly ExecutableNode _right;
    private readonly ComparisonOperatorTable _table;
    private readonly XPathCollation? _collation;

    /// <summary>Initializes a new instance of the <see cref="ValueComparisonNode"/> class.</summary>
    /// <param name="operator">The operator, one of eq, ne, lt, le, gt, and ge.</param>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="table">The operator table; entries added to it later are seen.</param>
    /// <param name="collation">The default collation of the static context for strings, <see langword="null"/> for the codepoint collation.</param>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="operator"/> is not a value comparison operator.</exception>
    public ValueComparisonNode(
        ComparisonOperator @operator,
        ExecutableNode left,
        ExecutableNode right,
        ComparisonOperatorTable table,
        XPathCollation? collation = null
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(
            (int)@operator,
            (int)ComparisonOperator.ValueEqual,
            nameof(@operator)
        );
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            (int)@operator,
            (int)ComparisonOperator.ValueGreaterThanOrEqual,
            nameof(@operator)
        );
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(table);

        _relation = ComparisonRelations.Of(@operator);
        _left = left;
        _right = right;
        _table = table;
        _collation = collation;
    }

    /// <summary>Gets the relation.</summary>
    public ComparisonRelation Relation => _relation;

    /// <summary>Gets the left operand.</summary>
    public ExecutableNode Left => _left;

    /// <summary>Gets the right operand.</summary>
    public ExecutableNode Right => _right;

    /// <inheritdoc />
    /// <exception cref="XPathException">An operand has more than one item, or the operand types have no operator (XPTY0004).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context) =>
        Compare(context) is { } truth ? XdmSequence.Create(XdmItem.FromBoolean(truth)) : XdmSequence.Empty;

    /// <inheritdoc />
    /// <exception cref="XPathException">An operand has more than one item, or the operand types have no operator (XPTY0004).</exception>
    /// <remarks>The empty sequence of an empty operand has the effective boolean value <see langword="false"/>.</remarks>
    public override bool EvaluateBoolean(XPathEvaluationContext context) => Compare(context) is true;

    // Null for the empty sequence.
    private bool? Compare(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var leftValue = _left.Evaluate(context);
        var rightValue = _right.Evaluate(context);
        if (_collation is null && ReferenceEquals(context.Annotations, UntypedAnnotationSource.Instance))
        {
            if (TryCompareText(leftValue, rightValue, out var textResult))
            {
                return textResult;
            }
        }

        var left = XPathAtomization.Atomize(leftValue, context.Annotations);
        var right = XPathAtomization.Atomize(rightValue, context.Annotations);
        if (left.IsEmpty || right.IsEmpty)
        {
            return null;
        }

        var leftItem = ComparisonOperands.ValueOperand(left);
        var rightItem = ComparisonOperands.ValueOperand(right);
        if (
            _collation is not null
            && TextComparison.TryCompare(_collation, _relation, leftItem, rightItem, out var holds)
        )
        {
            return holds;
        }

        return _table.TryGetDispatch(_relation, leftItem.TypeId, rightItem.TypeId, out var plain, out var contextual)
            ? plain is not null
                ? plain(_relation, leftItem, rightItem)
                : contextual!(_relation, leftItem, rightItem, context)
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // One untyped node (document, element, attribute, text) against a string or another such node: both are strings of the codepoint
    // collation, so the characters of the tree are compared without a string. Everything else takes the atomizing route.
    private bool TryCompareText(in XdmSequence left, in XdmSequence right, out bool holds)
    {
        holds = false;
        if (left.Count != 1 || right.Count != 1)
        {
            return false;
        }

        var leftItem = left[0];
        var rightItem = right[0];
        var leftIsText = TryGetUntypedText(leftItem, out var leftText);
        if (leftIsText && TryGetUntypedText(rightItem, out var rightText))
        {
            holds = HoldsText(leftText, rightText);
            return true;
        }

        if (leftIsText && rightItem.TypeId == XdmTypeId.XsString && rightItem.TryGetString(out var rightString))
        {
            holds = HoldsText(leftText, rightString.AsSpan());
            return true;
        }

        if (
            !leftIsText
            && leftItem.TypeId == XdmTypeId.XsString
            && leftItem.TryGetString(out var leftString)
            && TryGetUntypedText(rightItem, out var otherText)
        )
        {
            holds = HoldsText(leftString.AsSpan(), otherText);
            return true;
        }

        return false;
    }

    private static bool TryGetUntypedText(in XdmItem item, out ReadOnlySpan<char> text)
    {
        if (
            item.IsNode
            && item.TryGetNode(out var node)
            && node.Kind is XdmNodeKind.Document or XdmNodeKind.Element or XdmNodeKind.Attribute or XdmNodeKind.Text
            && node.Node.Tree is XmlDocumentTree tree
        )
        {
            text = tree.GetStringValueSpan(node.Node.Index);
            return true;
        }

        text = default;
        return false;
    }

    private bool HoldsText(ReadOnlySpan<char> left, ReadOnlySpan<char> right) =>
        _relation switch
        {
            ComparisonRelation.Equal => left.SequenceEqual(right),
            ComparisonRelation.NotEqual => !left.SequenceEqual(right),
            _ => ComparisonRelations.Holds(_relation, CodepointComparison.Compare(left, right)),
        };
}
