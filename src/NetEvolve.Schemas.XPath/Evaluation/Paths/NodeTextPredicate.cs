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
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A compiled predicate of the form <c>operand op literal</c> or <c>literal op operand</c>, where the operand is the context item or a
/// plain relative path of the child, attribute, or self axis and the literal is a string or a number, or of the form <c>path</c>, which
/// holds when the relative path has a node (#999). It decides for a candidate node without entering a focus, without a result sequence for
/// the operand, and without atomizing: the string value of each operand node is compared as characters with a string literal, and cast to
/// <c>xs:double</c> and compared with a numeric literal.
/// </summary>
/// <remarks>
/// <para>
/// This is the work <see cref="GeneralComparisonNode"/> does for a node of an untyped tree against a string or a number, so the answer, the
/// work charged, and the sequence size error are the same. For a number the untyped value is cast to <c>xs:double</c> and the literal is
/// promoted to it, as the general comparison does; a value that is not a number is FORG0001 (FOCA0001 beyond the digit cap), raised for the
/// first operand node that is tried, and only after the sequence size of the operand was checked, as the operand sequence is built first. It applies only while the annotation source of the evaluation is the untyped one and the
/// comparison has no default collation; for every other evaluation <see cref="TryAdmits"/> declines and the caller evaluates the
/// predicate node. The test of the last operand step is limited to element, attribute, and text tests, so every operand node has a string
/// value that is read from the tree. The object holds no evaluation state.
/// </para>
/// <para>
/// A path of several steps is walked depth first, as the path node does for its sequence, and charges the same work: one unit for each
/// node of each step. Every step before the last is bounded by the sequence size limit as the list of its nodes would be, the last step is
/// checked while its nodes are counted, and the pairs are charged after the walk. An existence predicate stops at the first node of the last
/// step, as the truth test of the path does, reads no value, and so does not depend on the annotation source or the collation.
/// </para>
/// </remarks>
internal sealed class NodeTextPredicate : CompiledNodePredicate
{
    private readonly ComparisonRelation _relation;
    private readonly string? _literal;
    private readonly double _number;
    private readonly bool _numeric;
    private readonly bool _literalIsLeft;
    private readonly Axis _axis;
    private readonly XPathNodeTest _test;
    private readonly bool _contextItem;
    private readonly bool _existence;
    private readonly AxisPathStep[]? _steps;
    private readonly SourceSpan _location;

    // A path of more steps than this keeps the generic form; the walk keeps one bound node test and one counter for each step on the stack.
    private const int MaxOperandSteps = 8;

    private NodeTextPredicate(
        ComparisonRelation relation,
        string? literal,
        double number,
        bool numeric,
        bool literalIsLeft,
        bool contextItem,
        Axis axis,
        XPathNodeTest test,
        SourceSpan location,
        bool existence = false,
        AxisPathStep[]? steps = null
    )
    {
        _existence = existence;
        _steps = steps;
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

    /// <summary>Gets a value indicating whether the predicate only tests whether a relative path has a node and reads no value.</summary>
    public bool IsExistence => _existence;

    /// <summary>Gets a value indicating whether the operand is the candidate itself.</summary>
    public bool IsContextItem => _contextItem;

    /// <inheritdoc />
    public override int OperandSteps => _contextItem ? 0 : _steps?.Length ?? 1;

    /// <summary>Recognizes the shape.</summary>
    /// <param name="predicate">The lowered predicate.</param>
    /// <returns>The compiled predicate, <see langword="null"/> for any other predicate.</returns>
    public static NodeTextPredicate? TryCreate(ExecutableNode predicate)
    {
        if (predicate is PathNode existence)
        {
            return TryCreateExistence(existence);
        }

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

        // XPath 4.0 compares a number by its exact value and casts the text to the primitive type of the literal, which the double of this
        // form cannot do, so the comparison takes the general route.
        if (numeric && comparison.UsesExactNumbers())
        {
            return null;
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
            operand is PathNode { Root: PathRoot.Relative, Limit: 0 } path
            && TryGetOperandSteps(path, out var steps)
            && steps[steps.Length - 1].Test.Kind
                is XPathNodeTestKind.Element
                    or XPathNodeTestKind.Attribute
                    or XPathNodeTestKind.Text
        )
        {
            return new NodeTextPredicate(
                comparison.Relation,
                literal,
                number,
                numeric,
                literalIsLeft,
                false,
                steps[0].Axis,
                steps[0].Test,
                path.Location,
                false,
                steps.Length == 1 ? null : steps
            );
        }

        return null;
    }

    // The path holds when it has a node: the truth test of a relative path of plain steps, which walks the steps depth first and stops at the
    // first node of the last step, in any order and with any axis.
    private static NodeTextPredicate? TryCreateExistence(PathNode path)
    {
        if (path.Root != PathRoot.Relative || path.Steps.Count is 0 or > MaxOperandSteps)
        {
            return null;
        }

        var steps = ToSteps(path);
        if (steps is null)
        {
            return null;
        }

        return new NodeTextPredicate(
            default,
            null,
            0,
            false,
            false,
            false,
            steps[0].Axis,
            steps[0].Test,
            path.Location,
            true,
            steps.Length == 1 ? null : steps
        );
    }

    // The plain child, attribute, and self steps of an operand path whose nodes arrive in document order without a sort.
    private static bool TryGetOperandSteps(PathNode path, out AxisPathStep[] steps)
    {
        steps = [];
        if (path.Steps.Count is 0 or > MaxOperandSteps)
        {
            return false;
        }

        for (var i = 0; i < path.Requirements.Count; i++)
        {
            if (path.Requirements[i] != XPathOrderRequirement.None)
            {
                return false;
            }
        }

        var found = ToSteps(path);
        if (found is null)
        {
            return false;
        }

        for (var i = 0; i < found.Length; i++)
        {
            if (found[i].Axis is not (Axis.Child or Axis.Attribute or Axis.Self))
            {
                return false;
            }
        }

        steps = found;
        return true;
    }

    // The steps of the path when each is a plain axis step, as the array of the path itself when it has that type.
    private static AxisPathStep[]? ToSteps(PathNode path)
    {
        var steps = path.Steps;
        for (var i = 0; i < steps.Count; i++)
        {
            if (steps[i] is not AxisPathStep { IsPlain: true })
            {
                return null;
            }
        }

        if (steps is AxisPathStep[] typed)
        {
            return typed;
        }

        var copy = new AxisPathStep[steps.Count];
        for (var i = 0; i < copy.Length; i++)
        {
            copy[i] = (AxisPathStep)steps[i];
        }

        return copy;
    }

    /// <inheritdoc />
    public override void Bind(XmlNameTable names, Span<XPathNodeMatcher> matchers)
    {
        if (_contextItem)
        {
            return;
        }

        if (_steps is null)
        {
            matchers[0] = _test.Bind(names);
            return;
        }

        for (var i = 0; i < _steps.Length; i++)
        {
            matchers[i] = _steps[i].Test.Bind(names);
        }
    }

    /// <summary>Decides the predicate for a candidate node.</summary>
    /// <param name="context">The evaluation context; its focus is neither read nor changed.</param>
    /// <param name="candidate">The candidate node.</param>
    /// <param name="matchers">The node tests of the operand, bound to the tree of the candidate by <see cref="Bind"/>.</param>
    /// <param name="holds">The truth of the predicate when the method returns <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when the evaluation needs the predicate node, with nothing charged.</returns>
    /// <exception cref="XPathException">The operand has more nodes than the sequence size limit allows.</exception>
    public bool TryAdmits(
        XPathEvaluationContext context,
        in XPathNode candidate,
        ReadOnlySpan<XPathNodeMatcher> matchers,
        out bool holds
    )
    {
        holds = false;
        if (_existence)
        {
            holds = _steps is null ? ExistsOne(context, candidate, matchers[0]) : Exists(context, candidate, matchers);
            return true;
        }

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
            holds = Holds(tree.GetStringValueSpan(candidate.Node.Index), context.Xsd11Floating, out var status);
            return status == CastStatus.Ok ? true : throw XPathErrors.Exception(status.ToErrorCode());
        }

        if (_steps is not null)
        {
            holds = Compare(context, tree, candidate, matchers);
            return true;
        }

        // The operand is walked completely before the pairs are tried, as the sequence of the path is built before the comparison.
        var count = 0;
        var found = false;
        var failure = CastStatus.Ok;
        var iterator = new XPathAxisIterator(candidate, _axis, matchers[0]);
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

                found = Holds(tree.GetStringValueSpan(node.Node.Index), context.Xsd11Floating, out failure);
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

    // Whether the one-step path has a node: the first node ends the walk, and every node visited is charged.
    private bool ExistsOne(XPathEvaluationContext context, in XPathNode candidate, in XPathNodeMatcher matcher)
    {
        var iterator = new XPathAxisIterator(candidate, _axis, matcher);
        if (!iterator.MoveNext())
        {
            return false;
        }

        context.Charge(1);
        return true;
    }

    // Whether the path of several steps has a node, walked depth first as the truth test of the path does.
    private bool Exists(XPathEvaluationContext context, in XPathNode candidate, ReadOnlySpan<XPathNodeMatcher> matchers)
    {
        Span<int> counts = stackalloc int[_steps!.Length];
        return Exists(context, 0, candidate, matchers, counts, context.Limits.MaxSequenceSize);
    }

    private bool Exists(
        XPathEvaluationContext context,
        int index,
        in XPathNode node,
        ReadOnlySpan<XPathNodeMatcher> matchers,
        Span<int> counts,
        int sizeLimit
    )
    {
        var steps = _steps!;
        var last = index == steps.Length - 1;
        var iterator = new XPathAxisIterator(node, steps[index].Axis, matchers[index]);
        while (iterator.MoveNext())
        {
            context.Charge(1);
            if (last)
            {
                return true;
            }

            // The list pipeline holds the nodes of a step in one list, which the sequence size limit bounds.
            if (++counts[index] > sizeLimit)
            {
                throw XPathLimitErrors.SequenceSize(sizeLimit, _location);
            }

            if (Exists(context, index + 1, iterator.Current, matchers, counts, sizeLimit))
            {
                return true;
            }
        }

        return false;
    }

    // The comparison of an operand of several steps: the nodes of the last step in document order, each compared until one matches or is not a number.
    private bool Compare(
        XPathEvaluationContext context,
        XmlDocumentTree tree,
        in XPathNode candidate,
        ReadOnlySpan<XPathNodeMatcher> matchers
    )
    {
        Span<int> counts = stackalloc int[_steps!.Length];
        var state = new CompareState(tree, context.Limits.MaxSequenceSize);
        Visit(context, 0, candidate, matchers, counts, ref state);

        // The pairs come after the walk, as the comparison runs after the path: the literal as the second operand charges each pair that was
        // tried, as the first operand it charges the whole second operand once.
        if (_literalIsLeft)
        {
            context.Charge(Math.Max(1, state.Count));
        }
        else if (state.Tried > 0)
        {
            context.Charge(state.Tried);
        }

        // A value that is not a number is raised after the charges, as the comparison runs after the path.
        return state.Failure != CastStatus.Ok ? throw XPathErrors.Exception(state.Failure.ToErrorCode()) : state.Found;
    }

    private void Visit(
        XPathEvaluationContext context,
        int index,
        in XPathNode node,
        ReadOnlySpan<XPathNodeMatcher> matchers,
        Span<int> counts,
        ref CompareState state
    )
    {
        var steps = _steps!;
        var last = index == steps.Length - 1;
        var iterator = new XPathAxisIterator(node, steps[index].Axis, matchers[index]);
        while (iterator.MoveNext())
        {
            context.Charge(1);
            if (!last)
            {
                // The list pipeline holds the nodes of a step in one list, which the sequence size limit bounds.
                if (++counts[index] > state.SizeLimit)
                {
                    throw XPathLimitErrors.SequenceSize(state.SizeLimit, _location);
                }

                Visit(context, index + 1, iterator.Current, matchers, counts, ref state);
                continue;
            }

            // The sequence of the path is bounded as its nodes are added.
            if (++state.Count > state.SizeLimit)
            {
                throw XPathLimitErrors.SequenceSize(state.SizeLimit, _location);
            }

            if (!state.Found && state.Failure == CastStatus.Ok)
            {
                state.Tried++;
                state.Found = Holds(
                    state.Tree.GetStringValueSpan(iterator.Current.Node.Index),
                    context.Xsd11Floating,
                    out state.Failure
                );
            }
        }
    }

    private struct CompareState(XmlDocumentTree tree, int sizeLimit)
    {
        public readonly XmlDocumentTree Tree = tree;
        public readonly int SizeLimit = sizeLimit;
        public int Count;
        public int Tried;
        public bool Found;
        public CastStatus Failure;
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
    private bool Holds(ReadOnlySpan<char> text, bool xsd11Floating, out CastStatus status)
    {
        status = CastStatus.Ok;
        if (_numeric)
        {
            status = PrimitiveConversions.ToDouble(text, out var value, xsd11Floating);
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
