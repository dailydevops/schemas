namespace NetEvolve.Schemas.XPath.Compilation.StaticTyping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Infers the static type of an expression (XQuery 1.0 and XPath 2.0 Formal Semantics, section 4, <c>statEnv |- Expr : Type</c>) for the
/// primary expressions, the operators, the paths, axes, filters, conditionals, and bindings, with the <c>fs:</c> function calls resolved. The type of every visited node goes into a side
/// table; the syntax tree is not touched. Internal; it runs only when the static typing option is on.
/// </summary>
/// <remarks>
/// <para>
/// Pessimistic: an expression form without a rule here (function calls, maps, arrays, and so on) has the type
/// <c>item()*</c> and is not entered. XPTY0004 is raised only where no combination of the operand types can succeed; an operand type
/// that is not known precisely (<c>item()</c>, <c>xs:anyAtomicType</c>) is accepted. XPTY0019 (XPTY0004 under XPath 4.0) is raised for a step over an operand that
/// cannot be a node, XPTY0020 for an axis step or a leading slash whose context item cannot be a node (XPTY0004 for the leading slash under XPath 4.0), and XPST0005 for a path, filter,
/// conditional, or binding expression whose static type is the empty sequence (the expression <c>()</c> itself is allowed).
/// </para>
/// <para>Limitation: an occurrence above one is not checked, because a static type keeps only five occurrences; the dynamic check stays.</para>
/// </remarks>
internal sealed partial class StaticTypeInferrer : SyntaxVisitor<StaticType>
{
    private static readonly XdmTypeId AnyAtomic = XdmTypes.Get("anyAtomicType");

    private static readonly StaticType Boolean = One(XdmTypeId.Boolean);
    private static readonly StaticType Integer = One(XdmTypeId.XsInteger);
    private static readonly StaticType ContextItem = StaticType.Of(StaticItemType.Item, StaticOccurrence.ExactlyOne);

    private readonly StaticTypeEnvironment _environment;
    private readonly XPathLimits _limits;
    private readonly Dictionary<SyntaxNode, StaticType> _types = [];
    private StaticType _context = ContextItem;

    // The operand that the focus of a simple map comes from, while the right operand is inferred; null in every other focus.
    private Expression? _contextSource;

    // The step of a path that is inferred next and what the path tells of its source: the name that the preceding name test selected, and
    // whether the source is the root that a leading slash selects. Only that step reads it.
    private AxisStep? _pathStep;
    private string? _pathPreviousName;
    private bool _pathFromRoot;
    private int _depth;

    /// <summary>Initializes a new instance of the <see cref="StaticTypeInferrer"/> class.</summary>
    /// <param name="environment">The inference environment.</param>
    /// <param name="limits">The limits the walk recurses under; <see langword="null"/> for <see cref="XPathLimits.Default"/>.</param>
    public StaticTypeInferrer(StaticTypeEnvironment environment, XPathLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(environment);

        _environment = environment;
        _limits = limits ?? XPathLimits.Default;
    }

    /// <summary>Infers the static type of an expression and of every expression below it that has a rule.</summary>
    /// <param name="syntax">The expression.</param>
    /// <returns>The static type.</returns>
    /// <exception cref="XPathException">The operands of an operator cannot match (XPTY0004), or the tree is too deep.</exception>
    public StaticType Infer(Expression syntax)
    {
        ArgumentNullException.ThrowIfNull(syntax);

        _limits.ThrowIfTooDeep(++_depth, syntax.Location);
        var type = syntax.Accept(this) ?? StaticType.AnyItems;
        _types[syntax] = type;
        _depth--;
        return type;
    }

    /// <summary>Gets the type that was inferred for a node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The type, <see langword="null"/> when the node was not visited.</returns>
    public StaticType? TypeOf(SyntaxNode node) => _types.TryGetValue(node, out var type) ? type : null;

    /// <inheritdoc />
    public override StaticType? VisitIntegerLiteral(IntegerLiteral node) => Integer;

    /// <inheritdoc />
    public override StaticType? VisitDecimalLiteral(DecimalLiteral node) => One(XdmTypeId.XsDecimal);

    /// <inheritdoc />
    public override StaticType? VisitDoubleLiteral(DoubleLiteral node) => One(XdmTypeId.XsDouble);

    /// <inheritdoc />
    public override StaticType? VisitStringLiteral(StringLiteral node) => One(XdmTypeId.XsString);

    /// <inheritdoc />
    public override StaticType? VisitContextItemExpression(ContextItemExpression node) => _context;

    /// <inheritdoc />
    public override StaticType? VisitVariableReference(VariableReference node) => _environment.VariableType(node.Name);

    /// <inheritdoc />
    public override StaticType? VisitParenthesizedExpression(ParenthesizedExpression node) =>
        node.Inner is null ? StaticType.Empty : Infer(node.Inner);

    /// <inheritdoc />
    public override StaticType? VisitSequenceExpression(SequenceExpression node)
    {
        var type = StaticType.Empty;
        foreach (var item in node.Items)
        {
            type = type.Concat(Infer(item));
        }

        return type;
    }

    /// <inheritdoc />
    public override StaticType? VisitLogicalExpression(LogicalExpression node)
    {
        _ = Infer(node.Left);
        _ = Infer(node.Right);
        return Boolean;
    }

    /// <inheritdoc />
    public override StaticType? VisitStringConcatExpression(StringConcatExpression node)
    {
        _ = Infer(node.Left);
        _ = Infer(node.Right);
        return One(XdmTypeId.XsString);
    }

    /// <inheritdoc />
    public override StaticType? VisitStringTemplateExpression(StringTemplateExpression node)
    {
        foreach (var part in node.Parts)
        {
            _ = Infer(part);
        }

        return One(XdmTypeId.XsString);
    }

    /// <inheritdoc />
    public override StaticType? VisitInstanceOfExpression(InstanceOfExpression node)
    {
        _ = Infer(node.Operand);
        return Boolean;
    }

    /// <inheritdoc />
    public override StaticType? VisitCastableExpression(CastableExpression node)
    {
        _ = Infer(node.Operand);
        return Boolean;
    }

    /// <inheritdoc />
    public override StaticType? VisitCoerceExpression(CoerceExpression node)
    {
        _ = Infer(node.Operand);
        return _environment.Convert(node.Type);
    }

    /// <inheritdoc />
    public override StaticType? VisitTreatExpression(TreatExpression node)
    {
        _ = Infer(node.Operand);
        return _environment.Convert(node.Type);
    }

    /// <inheritdoc />
    public override StaticType? VisitCastExpression(CastExpression node)
    {
        _ = Infer(node.Operand);
        var target = _environment.AtomicType(node.Type.Name);
        return StaticType.Of(target, node.Type.AllowsEmpty ? StaticOccurrence.ZeroOrOne : StaticOccurrence.ExactlyOne);
    }

    /// <inheritdoc />
    public override StaticType? VisitTypedCastableExpression(TypedCastableExpression node)
    {
        _ = Infer(node.Operand);
        return Boolean;
    }

    /// <inheritdoc />
    public override StaticType? VisitTypedCastExpression(TypedCastExpression node)
    {
        _ = Infer(node.Operand);
        return _environment.Convert(
            new SequenceType(
                node.Target.Location,
                node.Target,
                node.AllowsEmpty ? Occurrence.ZeroOrOne : Occurrence.ExactlyOne
            )
        );
    }

    /// <inheritdoc />
    public override StaticType? VisitRangeExpression(RangeExpression node)
    {
        var from = Atomize(Infer(node.From));
        var to = Atomize(Infer(node.To));
        if (from.Alternatives.Count == 0 || to.Alternatives.Count == 0)
        {
            return StaticType.Empty;
        }

        if (!AcceptsInteger(from) || !AcceptsInteger(to))
        {
            throw TypeError(node);
        }

        return Integer.Quantify(StaticOccurrence.ZeroOrMore);
    }

    /// <inheritdoc />
    public override StaticType? VisitUnaryExpression(UnaryExpression node)
    {
        var operand = Atomize(Infer(node.Operand));
        if (operand.Alternatives.Count == 0)
        {
            return StaticType.Empty;
        }

        StaticType? result = null;
        foreach (var alternative in operand.Alternatives)
        {
            var type = alternative.AtomicType;
            var kind = Classify(type);
            if (kind == AtomicKind.Unknown)
            {
                result = Join(result, AnyAtomic);
            }
            else if (kind == AtomicKind.Numeric)
            {
                result = Join(result, NumericType(Rank(type)));
            }
        }

        return result is null
            ? throw TypeError(node)
            : result.Quantify(AllowsEmpty(operand) ? StaticOccurrence.ZeroOrOne : StaticOccurrence.ExactlyOne);
    }

    /// <inheritdoc />
    public override StaticType? VisitArithmeticExpression(ArithmeticExpression node)
    {
        var left = Atomize(Infer(node.Left));
        var right = Atomize(Infer(node.Right));
        if (left.Alternatives.Count == 0 || right.Alternatives.Count == 0)
        {
            return StaticType.Empty;
        }

        StaticType? result = null;
        foreach (var a in left.Alternatives)
        {
            foreach (var b in right.Alternatives)
            {
                if (ArithmeticResult(node.Operator, a.AtomicType, b.AtomicType) is { } type)
                {
                    result = Join(result, type);
                }
            }
        }

        return result is null
            ? throw TypeError(node)
            : result.Quantify(
                AllowsEmpty(left) || AllowsEmpty(right) ? StaticOccurrence.ZeroOrOne : StaticOccurrence.ExactlyOne
            );
    }

    /// <inheritdoc />
    public override StaticType? VisitComparisonExpression(ComparisonExpression node)
    {
        var left = Infer(node.Left);
        var right = Infer(node.Right);
        var isGeneral = node.Operator <= ComparisonOperator.GeneralGreaterThanOrEqual;
        if (node.Operator >= ComparisonOperator.NodeIs)
        {
            if (!MayBeNode(left) || !MayBeNode(right))
            {
                throw TypeError(node);
            }
        }
        else
        {
            var leftAtoms = Atomize(left);
            var rightAtoms = Atomize(right);
            if (
                leftAtoms.Alternatives.Count > 0
                && rightAtoms.Alternatives.Count > 0
                && !AnyComparable(leftAtoms, rightAtoms)
            )
            {
                throw TypeError(node);
            }
        }

        if (isGeneral)
        {
            return Boolean;
        }

        if (left.Alternatives.Count == 0 || right.Alternatives.Count == 0)
        {
            return StaticType.Empty;
        }

        return AllowsEmpty(left) || AllowsEmpty(right) ? Boolean.Quantify(StaticOccurrence.ZeroOrOne) : Boolean;
    }

    /// <inheritdoc />
    public override StaticType? VisitSetExpression(SetExpression node)
    {
        var left = Infer(node.Left);
        var right = Infer(node.Right);
        if (!MayBeNode(left) || !MayBeNode(right))
        {
            throw TypeError(node);
        }

        var nodesLeft = Nodes(left);
        var nodesRight = Nodes(right);
        switch (node.Operator)
        {
            case SetOperator.Union:
                return nodesLeft.Concat(nodesRight);
            case SetOperator.Intersect:
                var common = nodesLeft
                    .Quantify(StaticOccurrence.ZeroOrMore)
                    .Intersect(nodesRight.Quantify(StaticOccurrence.ZeroOrMore));
                return common.Quantify(
                    AtMostOne(nodesLeft) || AtMostOne(nodesRight)
                        ? StaticOccurrence.ZeroOrOne
                        : StaticOccurrence.ZeroOrMore
                );
            default:
                return nodesLeft.Quantify(
                    AtMostOne(nodesLeft) ? StaticOccurrence.ZeroOrOne : StaticOccurrence.ZeroOrMore
                );
        }
    }

    /// <inheritdoc />
    public override StaticType? VisitPathExpression(PathExpression node)
    {
        var source = _contextSource;
        _contextSource = null;
        try
        {
            return InferPath(node);
        }
        finally
        {
            _contextSource = source;
        }
    }

    private StaticType? InferPath(PathExpression node)
    {
        var outer = _context;
        StaticType? current = null;
        if (node.Root != PathRoot.Relative)
        {
            var start = StepSource(outer);
            if (!MayBeNode(start))
            {
                // XPath 4.0 raises XPTY0004 for the leading slash on an item that is not a node, a map or an array; earlier versions XPTY0020.
                throw Error(
                    _environment.Context.Version == XPathVersion.V40
                        ? XPathErrorCodes.XPTY0004
                        : XPathErrorCodes.XPTY0020,
                    node
                );
            }

            // "/" is fn:root(self::node()) treat as document-node(); "//" adds the step descendant-or-self::node().
            current =
                node.Root != PathRoot.Root ? StaticType.Of(StaticItemType.AnyNode, StaticOccurrence.OneOrMore)
                : MayBeJNode(start) ? StaticType.Of(StaticItemType.Item, StaticOccurrence.ExactlyOne)
                : StaticType.Of(StaticItemType.Document(), StaticOccurrence.ExactlyOne);
        }

        var fromRoot = node.Root == PathRoot.Root && MayBeJNode(StepSource(outer));
        var previousName = default(string);
        foreach (var step in node.Steps)
        {
            if (current is null)
            {
                _context = outer;
            }
            else
            {
                var source = StepSource(current);
                if (!MayBeNode(source))
                {
                    throw Error(
                        _environment.Context.Version == XPathVersion.V40
                            ? XPathErrorCodes.XPTY0004
                            : XPathErrorCodes.XPTY0019,
                        node
                    );
                }

                _context = Nodes(source).Prime();
            }

            var type = InferPathStep(step, previousName, fromRoot && ReferenceEquals(step, node.Steps[0]));
            previousName = SelectedName(step);
            current = current is null
                ? type
                : type.Quantify(StaticOccurrences.Product(current.Quantifier, type.Quantifier));
            _ = NonEmpty(node, current);
        }

        _context = outer;
        return current;
    }

    private StaticType InferPathStep(Expression step, string? previousName, bool fromRoot)
    {
        var (outerStep, outerName, outerRoot) = (_pathStep, _pathPreviousName, _pathFromRoot);
        (_pathStep, _pathPreviousName, _pathFromRoot) = (step as AxisStep, previousName, fromRoot);
        try
        {
            return Infer(step);
        }
        finally
        {
            (_pathStep, _pathPreviousName, _pathFromRoot) = (outerStep, outerName, outerRoot);
        }
    }

    // The local name that every node selected by a step has: a name test on an axis that keeps the tested name (an element, an attribute, or a
    // JNode with that selector); a wildcard, a kind test, and the parent and ancestor axes give none.
    private static string? SelectedName(Expression step) =>
        step
            is AxisStep
            {
                Axis: Axis.Child or Axis.Descendant or Axis.DescendantOrSelf or Axis.Attribute or Axis.Self,
                Test: NameTest { Kind: NameTestKind.QualifiedName } name,
            }
            ? name.LocalName
            : null;

    /// <inheritdoc />
    public override StaticType? VisitAxisStep(AxisStep node)
    {
        var context = StepSource(_context);
        if (!MayBeNode(context))
        {
            // XPath 4.0 raises XPTY0004 for an axis step on an item that is not a node, a map or an array; earlier versions XPTY0020.
            throw Error(
                _environment.Context.Version == XPathVersion.V40 ? XPathErrorCodes.XPTY0004 : XPathErrorCodes.XPTY0020,
                node
            );
        }

        var item = _environment.NodeTestItem(node.Axis, node.Test);
        var source = Nodes(context);
        var fromRoot = ReferenceEquals(node, _pathStep) && _pathFromRoot;
        if (fromRoot)
        {
            // XPath 4.0: the root is a document node or the root JNode of a tree; neither has an attribute, a parent, or an element to be.
            source = StaticType.Of(StaticItemType.Document(), StaticOccurrence.ExactlyOne);
        }

        if (
            !CanReach(node.Axis, source, item)
            || (
                node is { Axis: Axis.Self, Test: NameTest { Kind: NameTestKind.QualifiedName } selected }
                && ReferenceEquals(node, _pathStep)
                && _pathPreviousName is { } previous
                && !string.Equals(previous, selected.LocalName, StringComparison.Ordinal)
            )
        )
        {
            // XPST0005: the node test intersected with the context type and with what the axis reaches leaves nothing.
            throw Error(XPathErrorCodes.XPST0005, node);
        }

        StaticType type;
        switch (node.Axis)
        {
            case Axis.Self:
                var self = Nodes(context).Prime();
                type =
                    item.Kind != StaticItemKind.AnyNode ? StaticType.Of(item, StaticOccurrence.ZeroOrOne)
                    : self.Alternatives.Count == 0 ? StaticType.Of(item, StaticOccurrence.ExactlyOne)
                    : self;
                break;
            case Axis.Parent:
                type = Containers(item, StaticOccurrence.ZeroOrOne);
                break;
            case Axis.Ancestor:
                type = Containers(item, StaticOccurrence.ZeroOrMore);
                break;
            case Axis.Attribute when item.Name is not null:
                type = StaticType.Of(item, StaticOccurrence.ZeroOrOne);
                break;
            default:
                type = StaticType.Of(item, StaticOccurrence.ZeroOrMore);
                break;
        }

        // The attribute and namespace axes are XNode only, and a kind test of XNodes matches no JNode.
        if (
            node.Axis is not (Axis.Attribute or Axis.Namespace)
            && node.Test is not KindTest or AnyKindTest or JNodeKindTest
            && MayBeJNode(context)
        )
        {
            type = StaticType.Of(StaticItemType.Item, type.Quantifier);
        }

        return Filter(type, node.Predicates);
    }

    /// <inheritdoc />
    public override StaticType? VisitFilterExpression(FilterExpression node) =>
        NonEmpty(node, Filter(Infer(node.Primary), node.Predicates));

    /// <inheritdoc />
    public override StaticType? VisitSimpleMapExpression(SimpleMapExpression node)
    {
        var left = Infer(node.Left);
        var (outer, outerSource) = (_context, _contextSource);
        _context = node.FixedFocus ? left : Focus(left);
        _contextSource = node.FixedFocus ? null : node.Left;
        var right = Infer(node.Right);
        (_context, _contextSource) = (outer, outerSource);
        return node.FixedFocus
            ? right
            : NonEmpty(node, right.Quantify(StaticOccurrences.Product(left.Quantifier, right.Quantifier)));
    }

    /// <inheritdoc />
    public override StaticType? VisitIfExpression(IfExpression node)
    {
        _ = Infer(node.Condition);
        var then = Infer(node.Then);
        return NonEmpty(node, then.Union(Infer(node.Else)));
    }

    /// <inheritdoc />
    public override StaticType? VisitForExpression(ForExpression node)
    {
        var bound = _environment.BoundCount;
        var occurrence = StaticOccurrence.ExactlyOne;
        foreach (var binding in node.Bindings)
        {
            var source = Infer(binding.Source);
            if (binding.Kind is not null)
            {
                // XPath 4.0: the number of members or entries is not known statically, and the variables hold any value.
                occurrence = StaticOccurrences.Product(occurrence, StaticOccurrence.ZeroOrMore);
                _environment.Bind(binding.Name, StaticType.AnyItems);
                if (binding.ValueName is not null)
                {
                    _environment.Bind(binding.ValueName, StaticType.AnyItems);
                }

                continue;
            }

            occurrence = StaticOccurrences.Product(occurrence, source.Quantifier);
            _environment.Bind(binding.Name, Focus(source));
        }

        var body = Infer(node.Return);
        _environment.Release(bound);
        var type = body.Quantify(StaticOccurrences.Product(occurrence, body.Quantifier));

        // A body written as () is deliberate, like the expression () itself, and QT3 expects such an iteration to be valid.
        return IsEmptyLiteral(node.Return) ? type : NonEmpty(node, type);
    }

    /// <inheritdoc />
    public override StaticType? VisitLetExpression(LetExpression node)
    {
        var bound = _environment.BoundCount;
        foreach (var binding in node.Bindings)
        {
            _environment.Bind(binding.Name, Infer(binding.Source));
        }

        var body = Infer(node.Return);
        _environment.Release(bound);
        return NonEmpty(node, body);
    }

    /// <inheritdoc />
    public override StaticType? VisitQuantifiedExpression(QuantifiedExpression node)
    {
        var bound = _environment.BoundCount;
        foreach (var binding in node.Bindings)
        {
            _environment.Bind(binding.Name, Focus(Infer(binding.Source)));
        }

        _ = Infer(node.Satisfies);
        _environment.Release(bound);
        return Boolean;
    }

    /// <inheritdoc />
    public override StaticType? VisitInlineFunctionExpression(InlineFunctionExpression node)
    {
        var bound = _environment.BoundCount;
        var (outer, outerSource) = (_context, _contextSource);
        var parameters = new StaticType[node.Parameters.Count];
        for (var i = 0; i < parameters.Length; i++)
        {
            var declared = node.Parameters[i].Type;
            parameters[i] = declared is null ? StaticType.AnyItems : _environment.Convert(declared);
            _environment.Bind(node.Parameters[i].Name, parameters[i]);
        }

        // The focus of the caller is not available in the body.
        (_context, _contextSource) = (ContextItem, null);
        var body = Infer(node.Body);
        (_context, _contextSource) = (outer, outerSource);
        _environment.Release(bound);
        var result = node.ReturnType is null ? body : _environment.Convert(node.ReturnType);
        return StaticType.Of(StaticItemType.Function(parameters, result), StaticOccurrence.ExactlyOne);
    }

    /// <inheritdoc />
    public override StaticType? VisitLookupExpression(LookupExpression node)
    {
        var operand = node.Operand is null ? _context : Infer(node.Operand);
        var key = node.Key is null ? null : Infer(node.Key);
        var acceptsArrayKey = key is null || AcceptsKey(key);

        // A name or an integer is one key; an expression or the wildcard gives any number of keys.
        var single = node.KeyKind is LookupKeyKind.Name or LookupKeyKind.Integer;
        StaticType? result = null;
        foreach (var alternative in operand.Alternatives)
        {
            StaticType? type;
            switch (alternative.Kind)
            {
                // An array takes an integer key only; a name or a key of another atomic type cannot succeed on it.
                case StaticItemKind.Array when node.KeyKind == LookupKeyKind.Name || !acceptsArrayKey:
                    type = null;
                    break;
                case StaticItemKind.Map or StaticItemKind.Array when alternative.Result is { } member:
                    type = member.Quantify(
                        single
                            ? StaticOccurrences.Product(StaticOccurrence.ZeroOrOne, member.Quantifier)
                            : StaticOccurrence.ZeroOrMore
                    );
                    break;
                case StaticItemKind.Item or StaticItemKind.Map or StaticItemKind.Array or StaticItemKind.Function:
                    type = StaticType.AnyItems;
                    break;
                default:
                    type = null;
                    break;
            }

            if (type is not null)
            {
                result = result is null ? type : result.Union(type);
            }
        }

        // An operand without a map, array, or function item type cannot be looked up; an empty operand gives the empty sequence.
        return result ?? (operand.Alternatives.Count == 0 ? StaticType.Empty : throw TypeError(node));
    }

    private static bool IsEmptyLiteral(Expression expression) =>
        expression is ParenthesizedExpression { Inner: null or ParenthesizedExpression { Inner: null } };

    private static XPathException Error(XPathErrorCode code, SyntaxNode node) =>
        XPathErrors.Exception(code, node.Location.Offset, node.Location.Length);

    // XPST0005: the static type of an expression other than the expression () must not be the empty sequence.
    private static StaticType NonEmpty(SyntaxNode node, StaticType type) =>
        type.Alternatives.Count == 0 ? throw Error(XPathErrorCodes.XPST0005, node) : type;

    // The type of the item that an iteration binds or a predicate tests: the prime type; an empty source widens to item().
    private static StaticType Focus(StaticType source) => source.Alternatives.Count == 0 ? ContextItem : source.Prime();

    // False only when no context alternative can reach an item of the node test along the axis; the axes not listed are never decided empty.
    private static bool CanReach(Axis axis, StaticType context, StaticItemType item)
    {
        if (
            axis is not (Axis.Self or Axis.Parent or Axis.Attribute or Axis.DescendantOrSelf)
            || context.Alternatives.Count == 0
        )
        {
            return true;
        }

        if (
            axis == Axis.Parent
            && item.Kind is not (StaticItemKind.AnyNode or StaticItemKind.Element or StaticItemKind.Document)
        )
        {
            return false;
        }

        foreach (var alternative in context.Alternatives)
        {
            var node = alternative.Kind == StaticItemKind.Item ? StaticItemType.AnyNode : alternative;
            var container =
                node.IntersectWith(StaticItemType.Element()) is not null
                || node.IntersectWith(StaticItemType.Document()) is not null;
            var reached = axis switch
            {
                Axis.Self => node.IntersectWith(item) is not null,
                Axis.Parent => node.Kind != StaticItemKind.Document,
                Axis.Attribute => node.IntersectWith(StaticItemType.Element()) is not null,
                _ => node.IntersectWith(item) is not null || container,
            };
            if (reached)
            {
                return true;
            }
        }

        return false;
    }

    private static StaticType Containers(StaticItemType item, StaticOccurrence occurrence) =>
        item.Kind == StaticItemKind.AnyNode
            ? StaticType
                .Of(StaticItemType.Element(), occurrence)
                .Union(StaticType.Of(StaticItemType.Document(), occurrence))
            : StaticType.Of(item, occurrence);

    // Predicates (Formal Semantics, 4.3.2): each one is typed with the context item of one item of the input. A predicate that gives a single
    // number is a position and keeps at most one item; any other predicate keeps any number up to that of the input.
    private StaticType Filter(StaticType input, IReadOnlyList<Expression> predicates)
    {
        if (predicates.Count == 0 || input.Alternatives.Count == 0)
        {
            return input;
        }

        var (outer, outerSource) = (_context, _contextSource);
        (_context, _contextSource) = (input.Prime(), null);
        var positional = false;
        foreach (var predicate in predicates)
        {
            positional |= IsPosition(Infer(predicate));
        }

        (_context, _contextSource) = (outer, outerSource);
        if (positional)
        {
            return input.Quantify(StaticOccurrence.ZeroOrOne);
        }

        return input.Quantify(AtMostOne(input) ? StaticOccurrence.ZeroOrOne : StaticOccurrence.ZeroOrMore);
    }

    private static bool IsPosition(StaticType type)
    {
        if (type.Alternatives.Count == 0 || !AtMostOne(type))
        {
            return false;
        }

        foreach (var alternative in type.Alternatives)
        {
            if (
                alternative.Kind != StaticItemKind.Atomic
                || !(
                    XdmTypes.IsDerivedFrom(alternative.AtomicType, XdmTypeId.XsDecimal)
                    || XdmTypes.IsDerivedFrom(alternative.AtomicType, XdmTypeId.XsFloat)
                    || XdmTypes.IsDerivedFrom(alternative.AtomicType, XdmTypeId.XsDouble)
                )
            )
            {
                return false;
            }
        }

        return true;
    }

    private static StaticType One(XdmTypeId type) =>
        StaticType.Of(StaticItemType.Atomic(type), StaticOccurrence.ExactlyOne);

    private static XPathException TypeError(SyntaxNode node) => Error(XPathErrorCodes.XPTY0004, node);

    private static StaticType Join(StaticType? current, XdmTypeId type) =>
        current is null ? One(type) : current.Union(One(type));

    private static bool AllowsEmpty(StaticType type) => StaticOccurrences.AllowsEmpty(type.Quantifier);

    private static bool AtMostOne(StaticType type) => !StaticOccurrences.AllowsMany(type.Quantifier);

    // Atomization (Formal Semantics, 3.3.1 fn:data): the atomic types of the items, with the occurrence of the operand. An array has any
    // number of members, a node of an unvalidated tree is untyped, and a node without typed content (comment, processing instruction) is a string.
    private static StaticType Atomize(StaticType type)
    {
        var occurrence = type.Quantifier;
        StaticType? result = null;
        foreach (var alternative in type.Alternatives)
        {
            switch (alternative.Kind)
            {
                case StaticItemKind.Atomic:
                    result = Join(result, alternative.AtomicType);
                    break;
                case StaticItemKind.Element:
                case StaticItemKind.Attribute:
                case StaticItemKind.Text:
                case StaticItemKind.Document:
                    result = Join(result, XdmTypeId.UntypedAtomic);
                    break;
                case StaticItemKind.Comment:
                case StaticItemKind.ProcessingInstruction:
                case StaticItemKind.NamespaceNode:
                    result = Join(result, XdmTypeId.XsString);
                    break;
                case StaticItemKind.Array:
                    occurrence = StaticOccurrences.Union(occurrence, StaticOccurrence.ZeroOrMore);
                    result = Join(result, AnyAtomic);
                    break;
                default:
                    result = Join(result, AnyAtomic);
                    break;
            }
        }

        return result is null ? StaticType.Empty : result.Quantify(occurrence);
    }

    // The node() items of a type; item() is read as node(), the other items cannot be an operand of a path or set operator.
    private static StaticType Nodes(StaticType type)
    {
        StaticType? result = null;
        foreach (var alternative in type.Alternatives)
        {
            var node = alternative.Kind == StaticItemKind.Item ? StaticItemType.AnyNode : alternative;
            if (IsNode(node))
            {
                var one = StaticType.Of(node, type.Quantifier);
                result = result is null ? one : result.Union(one);
            }
        }

        return result ?? StaticType.Empty;
    }

    private static bool IsNode(StaticItemType item) =>
        item.Kind
            is not (StaticItemKind.Atomic or StaticItemKind.Function or StaticItemKind.Map or StaticItemKind.Array);

    // An operand that is empty or has at least one item type that may be a node is accepted.
    private static bool MayBeNode(StaticType type)
    {
        if (type.Alternatives.Count == 0)
        {
            return true;
        }

        foreach (var alternative in type.Alternatives)
        {
            if (IsNode(alternative))
            {
                return true;
            }
        }

        return false;
    }

    // XPath 4.0: a path step turns a map or an array into the root of a tree of JNodes, so it is read as node().
    private StaticType StepSource(StaticType type)
    {
        if (_environment.Context.Version < XPathVersion.V40 || type.Alternatives.Count == 0)
        {
            return type;
        }

        StaticType? result = null;
        foreach (var alternative in type.Alternatives)
        {
            var item = alternative.Kind is StaticItemKind.Map or StaticItemKind.Array
                ? StaticItemType.AnyNode
                : alternative;
            var one = StaticType.Of(item, type.Quantifier);
            result = result is null ? one : result.Union(one);
        }

        return result!;
    }

    // XPath 4.0: item() and node() include JNodes, which the static type algebra does not name; a step from one gives item().
    private bool MayBeJNode(StaticType type)
    {
        if (_environment.Context.Version < XPathVersion.V40)
        {
            return false;
        }

        foreach (var alternative in type.Alternatives)
        {
            if (alternative.Kind is StaticItemKind.Item or StaticItemKind.AnyNode)
            {
                return true;
            }
        }

        return false;
    }

    private static bool AcceptsInteger(StaticType atoms)
    {
        foreach (var alternative in atoms.Alternatives)
        {
            var type = alternative.AtomicType;
            if (
                type == XdmTypeId.UntypedAtomic
                || type == AnyAtomic
                || XdmTypes.IsDerivedFrom(type, XdmTypeId.XsInteger)
                || Classify(type) == AtomicKind.Unknown
            )
            {
                return true;
            }
        }

        return false;
    }

    private static bool AnyComparable(StaticType left, StaticType right)
    {
        foreach (var a in left.Alternatives)
        {
            foreach (var b in right.Alternatives)
            {
                if (Comparable(a.AtomicType, b.AtomicType))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Comparable (general and value comparison): an untyped operand is cast to the type of the other one, so it always passes;
    // typed operands need the same primitive type, where the numeric types and xs:string with xs:anyURI count as one.
    private static bool Comparable(XdmTypeId a, XdmTypeId b)
    {
        if (a == XdmTypeId.UntypedAtomic || b == XdmTypeId.UntypedAtomic || a == AnyAtomic || b == AnyAtomic)
        {
            return true;
        }

        return Family(a) == Family(b);
    }

    private static XdmTypeId Family(XdmTypeId type)
    {
        var primitive = Primitive(type);
        if (primitive == XdmTypeId.XsFloat || primitive == XdmTypeId.XsDouble)
        {
            return XdmTypeId.XsDecimal;
        }

        return primitive == XdmTypeId.AnyUri ? XdmTypeId.XsString : primitive;
    }

    private static XdmTypeId Primitive(XdmTypeId type)
    {
        while (true)
        {
            var parent = XdmTypes.ParentOf(type);
            if (parent == AnyAtomic || parent.Value <= 0)
            {
                return type;
            }

            type = parent;
        }
    }

    private enum AtomicKind
    {
        Unknown,
        Numeric,
        YearMonthDuration,
        DayTimeDuration,
        DateTime,
        Date,
        Time,
        Other,
    }

    // A type that the arithmetic cannot place (xs:anyAtomicType, xs:duration, a user-defined type of an unknown base) is Unknown and passes.
    private static AtomicKind Classify(XdmTypeId type)
    {
        if (type == XdmTypeId.UntypedAtomic)
        {
            return AtomicKind.Numeric;
        }

        if (type == AnyAtomic)
        {
            return AtomicKind.Unknown;
        }

        var primitive = Primitive(type);
        if (primitive == XdmTypeId.XsDecimal || primitive == XdmTypeId.XsFloat || primitive == XdmTypeId.XsDouble)
        {
            return AtomicKind.Numeric;
        }

        if (primitive == XdmTypeId.Duration)
        {
            if (XdmTypes.IsDerivedFrom(type, XdmTypeId.YearMonthDuration))
            {
                return AtomicKind.YearMonthDuration;
            }

            return XdmTypes.IsDerivedFrom(type, XdmTypeId.DayTimeDuration)
                ? AtomicKind.DayTimeDuration
                : AtomicKind.Unknown;
        }

        if (primitive == XdmTypeId.DateTime)
        {
            return AtomicKind.DateTime;
        }

        if (primitive == XdmTypeId.Date)
        {
            return AtomicKind.Date;
        }

        if (primitive == XdmTypeId.Time)
        {
            return AtomicKind.Time;
        }

        return XdmTypes.NameOf(primitive) is null ? AtomicKind.Unknown : AtomicKind.Other;
    }

    // 0 xs:integer, 1 xs:decimal, 2 xs:float, 3 xs:double; an untyped operand is cast to xs:double.
    private static int Rank(XdmTypeId type)
    {
        if (XdmTypes.IsDerivedFrom(type, XdmTypeId.XsInteger))
        {
            return 0;
        }

        if (XdmTypes.IsDerivedFrom(type, XdmTypeId.XsDecimal))
        {
            return 1;
        }

        return XdmTypes.IsDerivedFrom(type, XdmTypeId.XsFloat) ? 2 : 3;
    }

    private static XdmTypeId NumericType(int rank) =>
        rank switch
        {
            0 => XdmTypeId.XsInteger,
            1 => XdmTypeId.XsDecimal,
            2 => XdmTypeId.XsFloat,
            _ => XdmTypeId.XsDouble,
        };

    private static XdmTypeId KindType(AtomicKind kind) =>
        kind switch
        {
            AtomicKind.YearMonthDuration => XdmTypeId.YearMonthDuration,
            AtomicKind.DayTimeDuration => XdmTypeId.DayTimeDuration,
            AtomicKind.DateTime => XdmTypeId.DateTime,
            AtomicKind.Date => XdmTypeId.Date,
            _ => XdmTypeId.Time,
        };

    private static bool IsDuration(AtomicKind kind) =>
        kind is AtomicKind.YearMonthDuration or AtomicKind.DayTimeDuration;

    private static bool IsMoment(AtomicKind kind) => kind is AtomicKind.DateTime or AtomicKind.Date or AtomicKind.Time;

    // A time shifted by a year-month duration has no result type.
    private static bool CanShift(AtomicKind moment, AtomicKind duration) =>
        !(moment == AtomicKind.Time && duration == AtomicKind.YearMonthDuration);

    // The operator table of XPath 2.0, section 3.4 (op:numeric-*, op:*-yearMonthDuration, op:*-dayTimeDuration, op:*-dateTimes).
    private static XdmTypeId? ArithmeticResult(ArithmeticOperator op, XdmTypeId left, XdmTypeId right)
    {
        var a = Classify(left);
        var b = Classify(right);
        if (a == AtomicKind.Unknown || b == AtomicKind.Unknown)
        {
            return AnyAtomic;
        }

        if (a == AtomicKind.Numeric && b == AtomicKind.Numeric)
        {
            var rank = Math.Max(Rank(left), Rank(right));
            return op switch
            {
                ArithmeticOperator.IntegerDivide => XdmTypeId.XsInteger,
                ArithmeticOperator.Divide => NumericType(Math.Max(rank, 1)),
                _ => NumericType(rank),
            };
        }

        var result = op switch
        {
            ArithmeticOperator.Add when IsMoment(a) && IsDuration(b) && CanShift(a, b) => KindType(a),
            ArithmeticOperator.Add when IsDuration(a) && IsMoment(b) && CanShift(b, a) => KindType(b),
            ArithmeticOperator.Add when IsDuration(a) && a == b => KindType(a),
            ArithmeticOperator.Subtract when IsDuration(a) && a == b => KindType(a),
            ArithmeticOperator.Subtract when IsMoment(a) && a == b => XdmTypeId.DayTimeDuration,
            ArithmeticOperator.Subtract when IsMoment(a) && IsDuration(b) && CanShift(a, b) => KindType(a),
            ArithmeticOperator.Multiply when IsDuration(a) && b == AtomicKind.Numeric => KindType(a),
            ArithmeticOperator.Multiply when a == AtomicKind.Numeric && IsDuration(b) => KindType(b),
            ArithmeticOperator.Divide when IsDuration(a) && b == AtomicKind.Numeric => KindType(a),
            ArithmeticOperator.Divide when IsDuration(a) && a == b => XdmTypeId.XsDecimal,
            _ => default,
        };
        return result == default ? null : result;
    }
}
