namespace NetEvolve.Schemas.XPath.Compilation.StaticTyping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Infers the static type of an expression (XQuery 1.0 and XPath 2.0 Formal Semantics, section 4, <c>statEnv |- Expr : Type</c>) for the
/// primary expressions and the operators, with the <c>fs:</c> function calls resolved. The type of every visited node goes into a side
/// table; the syntax tree is not touched. Internal; it runs only when the static typing option is on.
/// </summary>
/// <remarks>
/// <para>
/// Pessimistic: an expression form without a rule here (paths, loops, bindings, function calls, and so on) has the type
/// <c>item()*</c> and is not entered, so a variable that such a form binds can never be confused with a declared one. XPTY0004 is raised
/// only where no combination of the operand types can succeed; an operand type that is not known precisely (<c>item()</c>,
/// <c>xs:anyAtomicType</c>) is accepted.
/// </para>
/// <para>Limitation: an occurrence above one is not checked, because a static type keeps only five occurrences; the dynamic check stays.</para>
/// </remarks>
internal sealed partial class StaticTypeInferrer : SyntaxVisitor<StaticType>
{
    private static readonly XdmTypeId AnyAtomic = XdmTypes.Get("anyAtomicType");

    private static readonly StaticType Boolean = One(XdmTypeId.Boolean);
    private static readonly StaticType Integer = One(XdmTypeId.XsInteger);

    private readonly StaticTypeEnvironment _environment;
    private readonly XPathLimits _limits;
    private readonly Dictionary<SyntaxNode, StaticType> _types = [];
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
    public override StaticType? VisitContextItemExpression(ContextItemExpression node) =>
        StaticType.Of(StaticItemType.Item, StaticOccurrence.ExactlyOne);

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

    private static StaticType One(XdmTypeId type) =>
        StaticType.Of(StaticItemType.Atomic(type), StaticOccurrence.ExactlyOne);

    private static XPathException TypeError(SyntaxNode node) =>
        XPathErrors.Exception(XPathErrorCodes.XPTY0004, node.Location.Offset, node.Location.Length);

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
