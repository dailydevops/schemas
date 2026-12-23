namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A compiled predicate of the form <c>operand op literal</c> or <c>literal op operand</c>, where the operand is the context item or a
/// plain one-step path of the child, attribute, or self axis and the literal is a string or a number (#999). It decides for a candidate
/// node without entering a focus, without a result sequence for the operand, and without atomizing: the string value of each operand node
/// is compared as characters with a string literal, and cast to <c>xs:double</c> and compared with a numeric literal.
/// </summary>
/// <remarks>
/// <para>
/// This is the work <see cref="GeneralComparisonNode"/> does for a node of an untyped tree against a string or a number, so the answer, the
/// work charged, and the sequence size error are the same. For a number the untyped value is cast to <c>xs:double</c> and the literal is
/// promoted to it, as the general comparison does; a value that is not a number is FORG0001 (FOCA0001 beyond the digit cap), raised for the
/// first operand node that is tried, and only after the sequence size of the operand was checked, as the operand sequence is built first. It applies only while the annotation source of the evaluation is the untyped one and the
/// comparison has no default collation; for every other evaluation <see cref="TryAdmits"/> declines and the caller evaluates the
/// predicate node. The test of the operand step is limited to element, attribute, and text tests, so every operand node has a string value
/// that is read from the tree. The object holds no evaluation state.
/// </para>
/// </remarks>
internal sealed class NodeTextPredicate
{
    private readonly ComparisonRelation _relation;
    private readonly string? _literal;
    private readonly double _number;
    private readonly bool _numeric;
    private readonly bool _literalIsLeft;
    private readonly Axis _axis;
    private readonly XPathNodeTest _test;
    private readonly bool _contextItem;
    private readonly SourceSpan _location;

    private NodeTextPredicate(
        ComparisonRelation relation,
        string? literal,
        double number,
        bool numeric,
        bool literalIsLeft,
        bool contextItem,
        Axis axis,
        XPathNodeTest test,
        SourceSpan location
    )
    {
        _relation = relation;
        _literal = literal;
        _number = number;
        _numeric = numeric;
        _literalIsLeft = literalIsLeft;
        _contextItem = contextItem;
        _axis = axis;
        _test = test;
        _location = location;
    }

    /// <summary>Gets a value indicating whether the operand is the candidate itself.</summary>
    public bool IsContextItem => _contextItem;

    /// <summary>Recognizes the shape.</summary>
    /// <param name="predicate">The lowered predicate.</param>
    /// <returns>The compiled predicate, <see langword="null"/> for any other predicate.</returns>
    public static NodeTextPredicate? TryCreate(ExecutableNode predicate)
    {
        if (predicate is not GeneralComparisonNode { Collation: null } comparison)
        {
            return null;
        }

        var leftIsLiteral = TryGetLiteral(comparison.Left, out var literal, out var number, out var numeric);
        if (leftIsLiteral == TryGetLiteral(comparison.Right, out var other, out var otherNumber, out var otherNumeric))
        {
            return null;
        }

        var literalIsLeft = leftIsLiteral;
        if (!literalIsLeft)
        {
            literal = other;
            number = otherNumber;
            numeric = otherNumeric;
        }

        var operand = literalIsLeft ? comparison.Right : comparison.Left;
        if (operand is ContextItemNode)
        {
            return new NodeTextPredicate(
                comparison.Relation,
                literal,
                number,
                numeric,
                literalIsLeft,
                true,
                default,
                default,
                default
            );
        }

        if (
            operand is PathNode { Root: PathRoot.Relative, Limit: 0, Steps.Count: 1 } path
            && path.Steps[0] is AxisPathStep step
            && step.IsPlain
            && step.Axis is Axis.Child or Axis.Attribute or Axis.Self
            && step.Test.Kind is XPathNodeTestKind.Element or XPathNodeTestKind.Attribute or XPathNodeTestKind.Text
        )
        {
            return new NodeTextPredicate(
                comparison.Relation,
                literal,
                number,
                numeric,
                literalIsLeft,
                false,
                step.Axis,
                step.Test,
                path.Location
            );
        }

        return null;
    }

    /// <summary>Binds the node test of the operand to the name table of a tree.</summary>
    /// <param name="names">The name table.</param>
    /// <returns>The matcher.</returns>
    public XPathNodeMatcher Bind(XmlNameTable names) => _test.Bind(names);

    /// <summary>Decides the predicate for a candidate node.</summary>
    /// <param name="context">The evaluation context; its focus is neither read nor changed.</param>
    /// <param name="candidate">The candidate node.</param>
    /// <param name="matcher">The node test of the operand, bound to the tree of the candidate.</param>
    /// <param name="holds">The truth of the predicate when the method returns <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when the evaluation needs the predicate node, with nothing charged.</returns>
    /// <exception cref="XPathException">The operand has more nodes than the sequence size limit allows.</exception>
    public bool TryAdmits(
        XPathEvaluationContext context,
        in XPathNode candidate,
        in XPathNodeMatcher matcher,
        out bool holds
    )
    {
        holds = false;
        if (
            !ReferenceEquals(context.Annotations, UntypedAnnotationSource.Instance)
            || candidate.Node.Tree is not XmlDocumentTree tree
        )
        {
            return false;
        }

        if (_contextItem)
        {
            if (
                candidate.Kind
                is not (XdmNodeKind.Document or XdmNodeKind.Element or XdmNodeKind.Attribute or XdmNodeKind.Text)
            )
            {
                return false;
            }

            context.Charge(1);
            holds = Holds(tree.GetStringValueSpan(candidate.Node.Index), out var status);
            return status == CastStatus.Ok ? true : throw XPathErrors.Exception(status.ToErrorCode());
        }

        // The operand is walked completely before the pairs are tried, as the sequence of the path is built before the comparison.
        var count = 0;
        var found = false;
        var failure = CastStatus.Ok;
        var iterator = new XPathAxisIterator(candidate, _axis, matcher);
        while (iterator.MoveNext())
        {
            context.Charge(1);
            count++;
            if (!found && failure == CastStatus.Ok)
            {
                var node = iterator.Current;
                if (!_literalIsLeft)
                {
                    context.Charge(1);
                }

                found = Holds(tree.GetStringValueSpan(node.Node.Index), out failure);
            }
        }

        if (count > context.Limits.MaxSequenceSize)
        {
            throw XPathLimitErrors.SequenceSize(context.Limits.MaxSequenceSize, _location);
        }

        // The literal as the first operand is charged once for the whole second operand.
        if (_literalIsLeft)
        {
            context.Charge(Math.Max(1, count));
        }

        // A value that is not a number is raised after the size check and the charge of the operand, as the comparison runs after the path.
        if (failure != CastStatus.Ok)
        {
            throw XPathErrors.Exception(failure.ToErrorCode());
        }

        holds = found;
        return true;
    }

    // A string or a number: the literal of a comparison that the compiled form decides.
    private static bool TryGetLiteral(ExecutableNode node, out string? text, out double number, out bool numeric)
    {
        text = null;
        number = 0;
        numeric = false;
        if (node is not ConstantNode { Value: { Count: 1 } value })
        {
            return false;
        }

        if (value[0].TypeId == XdmTypeId.XsString)
        {
            return value[0].TryGetString(out text);
        }

        if (
            value[0].Kind
                is XdmItemKind.XsInteger
                    or XdmItemKind.XsDecimal
                    or XdmItemKind.XsFloat
                    or XdmItemKind.XsDouble
            && NumericPromotion.TryToDouble(value[0], out number)
        )
        {
            numeric = true;
            return true;
        }

        return false;
    }

    // The relation of the string value of an operand node and the literal, in the order of the operands. For a number the string value is
    // cast to xs:double first; the status is not Ok for a value that is not a number, and the result is then false.
    private bool Holds(ReadOnlySpan<char> text, out CastStatus status)
    {
        status = CastStatus.Ok;
        if (_numeric)
        {
            status = PrimitiveConversions.ToDouble(text, out var value);
            return status == CastStatus.Ok
                && (
                    _literalIsLeft
                        ? NumericComparison.Holds(_relation, _number, value)
                        : NumericComparison.Holds(_relation, value, _number)
                );
        }

        var literal = _literal.AsSpan();
        switch (_relation)
        {
            case ComparisonRelation.Equal:
                return text.SequenceEqual(literal);
            case ComparisonRelation.NotEqual:
                return !text.SequenceEqual(literal);
            default:
                var order = CodepointComparison.Compare(text, literal);
                return ComparisonRelations.Holds(_relation, _literalIsLeft ? -order : order);
        }
    }
}
