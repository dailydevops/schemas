namespace NetEvolve.Schemas.XPath.Compilation;

using NetEvolve.Schemas.XPath.Syntax.Tree;

// Double dispatch: the syntax node calls back the Visit method of its own kind, which invokes the lowering registered for
// that kind. A kind without a lowering yields null, which Lower reports as XP0002.
internal sealed partial class LoweringContext
{
    /// <inheritdoc />
    public override ExecutableNode? VisitSequenceExpression(SequenceExpression node) =>
        _registry.SequenceExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitForExpression(ForExpression node) =>
        _registry.ForExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitQuantifiedExpression(QuantifiedExpression node) =>
        _registry.QuantifiedExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitIfExpression(IfExpression node) => _registry.IfExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitLogicalExpression(LogicalExpression node) =>
        _registry.LogicalExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitComparisonExpression(ComparisonExpression node) =>
        _registry.ComparisonExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitRangeExpression(RangeExpression node) =>
        _registry.RangeExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitArithmeticExpression(ArithmeticExpression node) =>
        _registry.ArithmeticExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSetExpression(SetExpression node) =>
        _registry.SetExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitInstanceOfExpression(InstanceOfExpression node) =>
        _registry.InstanceOfExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitTreatExpression(TreatExpression node) =>
        _registry.TreatExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitCastableExpression(CastableExpression node) =>
        _registry.CastableExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitCastExpression(CastExpression node) =>
        _registry.CastExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitUnaryExpression(UnaryExpression node) =>
        _registry.UnaryExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitPathExpression(PathExpression node) =>
        _registry.PathExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAxisStep(AxisStep node) => _registry.AxisStepLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitFilterExpression(FilterExpression node) =>
        _registry.FilterExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitIntegerLiteral(IntegerLiteral node) =>
        _registry.IntegerLiteralLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitDecimalLiteral(DecimalLiteral node) =>
        _registry.DecimalLiteralLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitDoubleLiteral(DoubleLiteral node) =>
        _registry.DoubleLiteralLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitStringLiteral(StringLiteral node) =>
        _registry.StringLiteralLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitVariableReference(VariableReference node) =>
        _registry.VariableReferenceLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitParenthesizedExpression(ParenthesizedExpression node) =>
        _registry.ParenthesizedExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitContextItemExpression(ContextItemExpression node) =>
        _registry.ContextItemExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitFunctionCall(FunctionCall node) => _registry.FunctionCallLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitLetExpression(LetExpression node) =>
        _registry.LetExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSimpleMapExpression(SimpleMapExpression node) =>
        _registry.SimpleMapExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitStringConcatExpression(StringConcatExpression node) =>
        _registry.StringConcatExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitNamedFunctionReference(NamedFunctionReference node) =>
        _registry.NamedFunctionReferenceLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitDynamicFunctionCall(DynamicFunctionCall node) =>
        _registry.DynamicFunctionCallLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitInlineFunctionExpression(InlineFunctionExpression node) =>
        _registry.InlineFunctionExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitMapConstructor(MapConstructor node) =>
        _registry.MapConstructorLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSquareArrayConstructor(SquareArrayConstructor node) =>
        _registry.SquareArrayConstructorLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitCurlyArrayConstructor(CurlyArrayConstructor node) =>
        _registry.CurlyArrayConstructorLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitLookupExpression(LookupExpression node) =>
        _registry.LookupExpressionLowering(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitArrowExpression(ArrowExpression node) =>
        _registry.ArrowExpressionLowering(node, this);
}
