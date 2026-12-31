namespace NetEvolve.Schemas.XPath.Evaluation.Comparison;

using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a general comparison (XPath 2.0, 3.5.2): the operands are atomized, and the result is true when a pair of
/// an item of the first operand and an item of the second operand has the relation, tested by the value comparison of the relation
/// after the casts of <c>xs:untypedAtomic</c>; otherwise it is false. The pairs are tried in the order of the operands, and the
/// comparison ends at the first pair that holds.
/// </summary>
/// <remarks>
/// <para>
/// Which error a comparison raises, or whether it raises one, depends on the order of the pairs: the comparison ends at the first
/// match, as XPath 2.0, 3.5.2 allows, so <c>(1, "a") = 1</c> is true while <c>("a", 1) = 1</c> is XPTY0004.
/// </para>
/// <para>
/// A comparison of a single <c>xs:integer</c> with a range expression (<c>x = a to b</c>, or the range on the left) is decided from the bounds: the
/// range has an item with the relation exactly when <c>x</c> relates to the first or the last integer of a non-empty range. No range is built, so the
/// operands may be wider than 64 bits and the range size limit does not apply. Every other operand (an empty sequence, a node, an
/// <c>xs:untypedAtomic</c> value, a decimal, a double, a string, several items) takes the path over the materialized range, with its errors.
/// </para>
/// <para>
/// Limitation: XPath 1.0 compatibility mode is not applied here: the lowering selects <see cref="Compatibility.CompatibilityGeneralComparisonNode"/> for it. Both operands are atomized completely before the first pair is
/// tried. The cast of an <c>xs:untypedAtomic</c> item to <c>xs:double</c>, <c>xs:float</c>, <c>xs:boolean</c>, or <c>xs:integer</c>
/// (<see cref="Functions.Binding.UntypedAtomicCast"/>) allocates nothing, pinned by <c>UntypedAtomicCastAllocationTests</c>; only a
/// decimal, date and time, or duration target is boxed (#661). Pairs of items that need no cast allocate nothing.
/// </para>
/// </remarks>
internal sealed class GeneralComparisonNode : ExecutableNode
{
    private readonly ComparisonRelation _relation;
    private readonly ExecutableNode _left;
    private readonly ExecutableNode _right;
    private readonly ComparisonOperatorTable _table;
    private readonly XPathCollation? _collation;
    private readonly INamespaceContext? _namespaces;

    /// <summary>Initializes a new instance of the <see cref="GeneralComparisonNode"/> class.</summary>
    /// <param name="operator">The operator, one of =, !=, &lt;, &lt;=, &gt;, and &gt;=.</param>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="table">The operator table; entries added to it later are seen.</param>
    /// <param name="collation">The default collation of the static context for strings, <see langword="null"/> for the codepoint collation.</param>
    /// <param name="namespaces">The namespaces of the static context that resolve the prefix of an <c>xs:untypedAtomic</c> value compared with an <c>xs:QName</c> (XPath 3.0 and later); <see langword="null"/> when that comparison is a type error.</param>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="operator"/> is not a general comparison operator.</exception>
    public GeneralComparisonNode(
        ComparisonOperator @operator,
        ExecutableNode left,
        ExecutableNode right,
        ComparisonOperatorTable table,
        XPathCollation? collation = null,
        INamespaceContext? namespaces = null
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(
            (int)@operator,
            (int)ComparisonOperator.GeneralEqual,
            nameof(@operator)
        );
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            (int)@operator,
            (int)ComparisonOperator.GeneralGreaterThanOrEqual,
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
        _namespaces = namespaces;
    }

    /// <summary>Gets the relation.</summary>
    public ComparisonRelation Relation => _relation;

    /// <summary>Gets the left operand.</summary>
    public ExecutableNode Left => _left;

    /// <summary>Gets the right operand.</summary>
    public ExecutableNode Right => _right;

    /// <summary>Determines whether the comparison follows XPath 4.0, which compares numbers by their exact values.</summary>
    /// <remarks>A method and not a property: the characterization of the lowered trees renders the properties of the nodes.</remarks>
    /// <returns><see langword="true"/> for XPath 4.0.</returns>
    internal bool UsesExactNumbers() => _table.ExactNumbers;

    /// <summary>Gets the default collation for strings, <see langword="null"/> for the codepoint collation.</summary>
    public XPathCollation? Collation => _collation;

    /// <inheritdoc />
    /// <exception cref="XPathException">An <c>xs:untypedAtomic</c> item is not a value of the type it is cast to (FORG0001), or the types of a pair have no operator (XPTY0004).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context) =>
        XdmSequence.Create(XdmItem.FromBoolean(EvaluateBoolean(context)));

    /// <inheritdoc />
    /// <exception cref="XPathException">An <c>xs:untypedAtomic</c> item is not a value of the type it is cast to (FORG0001), or the types of a pair have no operator (XPTY0004).</exception>
    public override bool EvaluateBoolean(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        XdmSequence left;
        XdmSequence right;
        if (_right is RangeNode rangeRight)
        {
            left = _left.Evaluate(context);
            var hasItems = rangeRight.TryGetWideBounds(context, out var first, out var last);
            if (TryGetSingleInteger(left, out var value))
            {
                return hasItems && HoldsForRange(_relation, value, first, last);
            }

            right = hasItems ? rangeRight.Materialize(context, first, last) : XdmSequence.Empty;
        }
        else if (_left is RangeNode rangeLeft)
        {
            var hasItems = rangeLeft.TryGetWideBounds(context, out var first, out var last);
            right = _right.Evaluate(context);
            if (TryGetSingleInteger(right, out var value))
            {
                return hasItems && HoldsForRange(Mirror(_relation), value, first, last);
            }

            left = hasItems ? rangeLeft.Materialize(context, first, last) : XdmSequence.Empty;
        }
        else
        {
            left = _left.Evaluate(context);
            right = _right.Evaluate(context);
        }

        return Compare(left, right, context);
    }

    private static bool TryGetSingleInteger(in XdmSequence sequence, out BigInteger value)
    {
        value = default;
        return sequence.Count == 1 && sequence[0].TryGetBigInteger(out value);
    }

    // The relation turned around: n op x holds exactly when x Mirror(op) n holds.
    private static ComparisonRelation Mirror(ComparisonRelation relation) =>
        relation switch
        {
            ComparisonRelation.LessThan => ComparisonRelation.GreaterThan,
            ComparisonRelation.LessThanOrEqual => ComparisonRelation.GreaterThanOrEqual,
            ComparisonRelation.GreaterThan => ComparisonRelation.LessThan,
            ComparisonRelation.GreaterThanOrEqual => ComparisonRelation.LessThanOrEqual,
            _ => relation,
        };

    // Whether some integer n of the non-empty range first to last has value op n.
    private static bool HoldsForRange(
        ComparisonRelation relation,
        BigInteger value,
        BigInteger first,
        BigInteger last
    ) =>
        relation switch
        {
            ComparisonRelation.Equal => value >= first && value <= last,
            ComparisonRelation.NotEqual => first != last || value != first,
            ComparisonRelation.LessThan => value < last,
            ComparisonRelation.LessThanOrEqual => value <= last,
            ComparisonRelation.GreaterThan => value > first,
            _ => value >= first,
        };

    private bool Compare(XdmSequence left, XdmSequence right, XPathEvaluationContext context)
    {
        var leftCount = left.Count;
        var rightCount = right.Count;

        // A function item (an array) atomizes to several items, and a typed annotation source may type a node: both take the atomizing route.
        if (
            !ReferenceEquals(context.Annotations, UntypedAnnotationSource.Instance)
            || _collation is not null
            || HasFunction(left, leftCount)
            || HasFunction(right, rightCount)
        )
        {
            return EvaluateAtomized(
                XPathAtomization.Atomize(left, context.Annotations),
                XPathAtomization.Atomize(right, context.Annotations),
                context
            );
        }

        for (var i = 0; i < leftCount; i++)
        {
            context.Charge(Math.Max(1, rightCount));
            var leftItem = left[i];
            var leftIsText = TryGetUntypedText(leftItem, out var leftText);
            for (var j = 0; j < rightCount; j++)
            {
                var rightItem = right[j];
                var holds = leftIsText
                    ? TryGetUntypedText(rightItem, out var rightText)
                        ? HoldsText(leftText, rightText)
                        : HoldsTextAndItem(leftText, Atomize(rightItem), true, context)
                    : TryGetUntypedText(rightItem, out var text)
                        ? HoldsTextAndItem(text, Atomize(leftItem), false, context)
                        : Holds(Atomize(leftItem), Atomize(rightItem), context);
                if (holds)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool EvaluateAtomized(XdmSequence left, XdmSequence right, XPathEvaluationContext context)
    {
        var leftCount = left.Count;
        var rightCount = right.Count;

        for (var i = 0; i < leftCount; i++)
        {
            context.Charge(Math.Max(1, rightCount));
            for (var j = 0; j < rightCount; j++)
            {
                if (Holds(left[i], right[j], context))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasFunction(in XdmSequence sequence, int count)
    {
        for (var i = 0; i < count; i++)
        {
            if (sequence[i].Kind is XdmItemKind.Function or XdmItemKind.JNode)
            {
                return true;
            }
        }

        return false;
    }

    // The nodes that atomize to xs:untypedAtomic under the untyped annotation source, read as characters of their tree.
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

    private static XdmItem Atomize(in XdmItem item) =>
        item.IsNode && item.TryGetNode(out var node) ? node.TypedValue() : item;

    // Two xs:untypedAtomic operands are compared as strings.
    private bool HoldsText(ReadOnlySpan<char> left, ReadOnlySpan<char> right) =>
        _relation switch
        {
            ComparisonRelation.Equal => left.SequenceEqual(right),
            ComparisonRelation.NotEqual => !left.SequenceEqual(right),
            _ => ComparisonRelations.Holds(_relation, CodepointComparison.Compare(left, right)),
        };

    // The same casts and comparisons as ComparisonOperands.CastUntypedAtomic followed by the operator table, for the pairs that need
    // no table: a string or URI, and a number. Every other pair takes the table route with the materialized string.
    private bool HoldsTextAndItem(
        ReadOnlySpan<char> text,
        in XdmItem other,
        bool textIsLeft,
        XPathEvaluationContext context
    )
    {
        if (other.TypeId == XdmTypeId.XsString || other.TypeId == XdmTypeId.AnyUri)
        {
            _ = other.TryGetString(out var value) || other.TryGetAnyUri(out value);
            var order = textIsLeft ? 1 : -1;
            return _relation switch
            {
                ComparisonRelation.Equal => text.SequenceEqual(value.AsSpan()),
                ComparisonRelation.NotEqual => !text.SequenceEqual(value.AsSpan()),
                _ => ComparisonRelations.Holds(_relation, order * CodepointComparison.Compare(text, value.AsSpan())),
            };
        }

        if (_table.ExactNumbers && other.Kind is XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsFloat)
        {
            // XPath 4.0: the text is cast to the primitive type of the number, and the two are compared by their exact values.
            var cast = ComparisonOperands.CastToNumber(text.ToString(), in other, context.Xsd11Floating);
            return textIsLeft
                ? NumericComparison.CompareExact(_relation, cast, other)
                : NumericComparison.CompareExact(_relation, other, cast);
        }

        if (other.Kind is XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsFloat or XdmItemKind.XsDouble)
        {
            var number = UntypedAtomicCast.ToDouble(text, context.Xsd11Floating);
            _ = NumericPromotion.TryToDouble(other, out var otherNumber);
            return textIsLeft
                ? NumericComparison.Holds(_relation, number, otherNumber)
                : NumericComparison.Holds(_relation, otherNumber, number);
        }

        var untyped = XdmItem.FromUntypedAtomic(text.ToString());
        return textIsLeft ? Holds(untyped, other, context) : Holds(other, untyped, context);
    }

    private bool Holds(XdmItem left, XdmItem right, XPathEvaluationContext context)
    {
        ComparisonOperands.CastUntypedAtomic(
            ref left,
            ref right,
            context.UnboundedTemporal,
            context.Xsd11Floating || YearNumbering.Xsd11,
            _namespaces,
            _table.ExactNumbers
        );

        if (_collation is not null && TextComparison.TryCompare(_collation, _relation, left, right, out var holds))
        {
            return holds;
        }

        return _table.TryGetContextual(_relation, left.TypeId, right.TypeId, out var implementation)
            ? implementation!(_relation, left, right, context)
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
