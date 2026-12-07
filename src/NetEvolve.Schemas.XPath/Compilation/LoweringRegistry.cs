namespace NetEvolve.Schemas.XPath.Compilation;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The lowerings by syntax node kind. Each evaluation folder registers the lowerings of its own node kinds; there is no
/// central switch in the folders. The typed delegates sit in one field per node kind, so a lowering is reached through
/// the double dispatch of the syntax tree (see <see cref="LoweringContext"/>) without a type-keyed lookup, a wrapper
/// delegate, or a cast. Not thread-safe for registration: fill it before compiling; afterwards it is read-only.
/// </summary>
internal sealed class LoweringRegistry
{
    private readonly HashSet<Type> _registered = [];

    internal Func<SequenceExpression, LoweringContext, ExecutableNode>? SequenceExpressionLowering;
    internal Func<ForExpression, LoweringContext, ExecutableNode>? ForExpressionLowering;
    internal Func<QuantifiedExpression, LoweringContext, ExecutableNode>? QuantifiedExpressionLowering;
    internal Func<IfExpression, LoweringContext, ExecutableNode>? IfExpressionLowering;
    internal Func<LogicalExpression, LoweringContext, ExecutableNode>? LogicalExpressionLowering;
    internal Func<ComparisonExpression, LoweringContext, ExecutableNode>? ComparisonExpressionLowering;
    internal Func<RangeExpression, LoweringContext, ExecutableNode>? RangeExpressionLowering;
    internal Func<ArithmeticExpression, LoweringContext, ExecutableNode>? ArithmeticExpressionLowering;
    internal Func<SetExpression, LoweringContext, ExecutableNode>? SetExpressionLowering;
    internal Func<InstanceOfExpression, LoweringContext, ExecutableNode>? InstanceOfExpressionLowering;
    internal Func<TreatExpression, LoweringContext, ExecutableNode>? TreatExpressionLowering;
    internal Func<CastableExpression, LoweringContext, ExecutableNode>? CastableExpressionLowering;
    internal Func<CastExpression, LoweringContext, ExecutableNode>? CastExpressionLowering;
    internal Func<UnaryExpression, LoweringContext, ExecutableNode>? UnaryExpressionLowering;
    internal Func<PathExpression, LoweringContext, ExecutableNode>? PathExpressionLowering;
    internal Func<AxisStep, LoweringContext, ExecutableNode>? AxisStepLowering;
    internal Func<FilterExpression, LoweringContext, ExecutableNode>? FilterExpressionLowering;
    internal Func<IntegerLiteral, LoweringContext, ExecutableNode>? IntegerLiteralLowering;
    internal Func<DecimalLiteral, LoweringContext, ExecutableNode>? DecimalLiteralLowering;
    internal Func<DoubleLiteral, LoweringContext, ExecutableNode>? DoubleLiteralLowering;
    internal Func<StringLiteral, LoweringContext, ExecutableNode>? StringLiteralLowering;
    internal Func<VariableReference, LoweringContext, ExecutableNode>? VariableReferenceLowering;
    internal Func<ParenthesizedExpression, LoweringContext, ExecutableNode>? ParenthesizedExpressionLowering;
    internal Func<ContextItemExpression, LoweringContext, ExecutableNode>? ContextItemExpressionLowering;
    internal Func<FunctionCall, LoweringContext, ExecutableNode>? FunctionCallLowering;
    internal Func<LetExpression, LoweringContext, ExecutableNode>? LetExpressionLowering;
    internal Func<SimpleMapExpression, LoweringContext, ExecutableNode>? SimpleMapExpressionLowering;
    internal Func<StringConcatExpression, LoweringContext, ExecutableNode>? StringConcatExpressionLowering;
    internal Func<NamedFunctionReference, LoweringContext, ExecutableNode>? NamedFunctionReferenceLowering;
    internal Func<DynamicFunctionCall, LoweringContext, ExecutableNode>? DynamicFunctionCallLowering;
    internal Func<InlineFunctionExpression, LoweringContext, ExecutableNode>? InlineFunctionExpressionLowering;
    internal Func<MapConstructor, LoweringContext, ExecutableNode>? MapConstructorLowering;
    internal Func<SquareArrayConstructor, LoweringContext, ExecutableNode>? SquareArrayConstructorLowering;
    internal Func<CurlyArrayConstructor, LoweringContext, ExecutableNode>? CurlyArrayConstructorLowering;
    internal Func<LookupExpression, LoweringContext, ExecutableNode>? LookupExpressionLowering;
    internal Func<ArrowExpression, LoweringContext, ExecutableNode>? ArrowExpressionLowering;

    /// <summary>Registers the lowering of a node kind.</summary>
    /// <typeparam name="TNode">The syntax node kind, matched by exact type.</typeparam>
    /// <param name="lowering">The lowering.</param>
    /// <exception cref="InvalidOperationException">The node kind already has a lowering.</exception>
    public void Register<TNode>(Func<TNode, LoweringContext, ExecutableNode> lowering)
        where TNode : SyntaxNode
    {
        ArgumentNullException.ThrowIfNull(lowering);

        if (!_registered.Add(typeof(TNode)))
        {
            throw new InvalidOperationException($"A lowering for '{typeof(TNode).Name}' is already registered.");
        }

        if (false) { }
        else if (typeof(TNode) == typeof(SequenceExpression))
        {
            Assign(ref SequenceExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(ForExpression))
        {
            Assign(ref ForExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(QuantifiedExpression))
        {
            Assign(ref QuantifiedExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(IfExpression))
        {
            Assign(ref IfExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(LogicalExpression))
        {
            Assign(ref LogicalExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(ComparisonExpression))
        {
            Assign(ref ComparisonExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(RangeExpression))
        {
            Assign(ref RangeExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(ArithmeticExpression))
        {
            Assign(ref ArithmeticExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(SetExpression))
        {
            Assign(ref SetExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(InstanceOfExpression))
        {
            Assign(ref InstanceOfExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(TreatExpression))
        {
            Assign(ref TreatExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(CastableExpression))
        {
            Assign(ref CastableExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(CastExpression))
        {
            Assign(ref CastExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(UnaryExpression))
        {
            Assign(ref UnaryExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(PathExpression))
        {
            Assign(ref PathExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(AxisStep))
        {
            Assign(ref AxisStepLowering, lowering);
        }
        else if (typeof(TNode) == typeof(FilterExpression))
        {
            Assign(ref FilterExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(IntegerLiteral))
        {
            Assign(ref IntegerLiteralLowering, lowering);
        }
        else if (typeof(TNode) == typeof(DecimalLiteral))
        {
            Assign(ref DecimalLiteralLowering, lowering);
        }
        else if (typeof(TNode) == typeof(DoubleLiteral))
        {
            Assign(ref DoubleLiteralLowering, lowering);
        }
        else if (typeof(TNode) == typeof(StringLiteral))
        {
            Assign(ref StringLiteralLowering, lowering);
        }
        else if (typeof(TNode) == typeof(VariableReference))
        {
            Assign(ref VariableReferenceLowering, lowering);
        }
        else if (typeof(TNode) == typeof(ParenthesizedExpression))
        {
            Assign(ref ParenthesizedExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(ContextItemExpression))
        {
            Assign(ref ContextItemExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(FunctionCall))
        {
            Assign(ref FunctionCallLowering, lowering);
        }
        else if (typeof(TNode) == typeof(LetExpression))
        {
            Assign(ref LetExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(SimpleMapExpression))
        {
            Assign(ref SimpleMapExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(StringConcatExpression))
        {
            Assign(ref StringConcatExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(NamedFunctionReference))
        {
            Assign(ref NamedFunctionReferenceLowering, lowering);
        }
        else if (typeof(TNode) == typeof(DynamicFunctionCall))
        {
            Assign(ref DynamicFunctionCallLowering, lowering);
        }
        else if (typeof(TNode) == typeof(InlineFunctionExpression))
        {
            Assign(ref InlineFunctionExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(MapConstructor))
        {
            Assign(ref MapConstructorLowering, lowering);
        }
        else if (typeof(TNode) == typeof(SquareArrayConstructor))
        {
            Assign(ref SquareArrayConstructorLowering, lowering);
        }
        else if (typeof(TNode) == typeof(CurlyArrayConstructor))
        {
            Assign(ref CurlyArrayConstructorLowering, lowering);
        }
        else if (typeof(TNode) == typeof(LookupExpression))
        {
            Assign(ref LookupExpressionLowering, lowering);
        }
        else if (typeof(TNode) == typeof(ArrowExpression))
        {
            Assign(ref ArrowExpressionLowering, lowering);
        }
        else
        {
            _ = _registered.Remove(typeof(TNode));
            throw new InvalidOperationException($"'{typeof(TNode).Name}' is not a concrete syntax node kind.");
        }
    }

    internal bool IsRegistered(Type nodeType) => _registered.Contains(nodeType);

    // The JIT folds the typeof(TNode) checks above, so the cast is the identity for the matching kind.
    private static void Assign<TField, TNode>(
        ref Func<TField, LoweringContext, ExecutableNode>? field,
        Func<TNode, LoweringContext, ExecutableNode> lowering
    ) => field = (Func<TField, LoweringContext, ExecutableNode>)(object)lowering;
}
