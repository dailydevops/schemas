namespace NetEvolve.Schemas.XPath.Compilation;

using NetEvolve.Schemas.XPath.Syntax.Tree;

// Double dispatch: the syntax node calls back the Visit method of its own kind, which invokes the lowering registered for
// that kind. A kind without a lowering yields null, which Lower reports as XP0002.
internal sealed partial class LoweringContext
{
    /// <inheritdoc />
    public override ExecutableNode? VisitQualifiedName(QualifiedName node) =>
        _registry.QualifiedNameLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSequenceExpression(SequenceExpression node) =>
        _registry.SequenceExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitVariableBinding(VariableBinding node) =>
        _registry.VariableBindingLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitForExpression(ForExpression node) =>
        _registry.ForExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitQuantifiedExpression(QuantifiedExpression node) =>
        _registry.QuantifiedExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitIfExpression(IfExpression node) =>
        _registry.IfExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitLogicalExpression(LogicalExpression node) =>
        _registry.LogicalExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitComparisonExpression(ComparisonExpression node) =>
        _registry.ComparisonExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitRangeExpression(RangeExpression node) =>
        _registry.RangeExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitArithmeticExpression(ArithmeticExpression node) =>
        _registry.ArithmeticExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSetExpression(SetExpression node) =>
        _registry.SetExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSequenceType(SequenceType node) =>
        _registry.SequenceTypeLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSingleType(SingleType node) =>
        _registry.SingleTypeLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitInstanceOfExpression(InstanceOfExpression node) =>
        _registry.InstanceOfExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitTreatExpression(TreatExpression node) =>
        _registry.TreatExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitCastableExpression(CastableExpression node) =>
        _registry.CastableExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitCastExpression(CastExpression node) =>
        _registry.CastExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitUnaryExpression(UnaryExpression node) =>
        _registry.UnaryExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitPathExpression(PathExpression node) =>
        _registry.PathExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAxisStep(AxisStep node) => _registry.AxisStepLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitFilterExpression(FilterExpression node) =>
        _registry.FilterExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitIntegerLiteral(IntegerLiteral node) =>
        _registry.IntegerLiteralLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitDecimalLiteral(DecimalLiteral node) =>
        _registry.DecimalLiteralLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitDoubleLiteral(DoubleLiteral node) =>
        _registry.DoubleLiteralLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitStringLiteral(StringLiteral node) =>
        _registry.StringLiteralLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitVariableReference(VariableReference node) =>
        _registry.VariableReferenceLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitParenthesizedExpression(ParenthesizedExpression node) =>
        _registry.ParenthesizedExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitContextItemExpression(ContextItemExpression node) =>
        _registry.ContextItemExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitFunctionCall(FunctionCall node) =>
        _registry.FunctionCallLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitNameTest(NameTest node) => _registry.NameTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAnyKindTest(AnyKindTest node) =>
        _registry.AnyKindTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitDocumentTest(DocumentTest node) =>
        _registry.DocumentTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitTextTest(TextTest node) => _registry.TextTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitCommentTest(CommentTest node) =>
        _registry.CommentTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitProcessingInstructionTest(ProcessingInstructionTest node) =>
        _registry.ProcessingInstructionTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAttributeTest(AttributeTest node) =>
        _registry.AttributeTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSchemaAttributeTest(SchemaAttributeTest node) =>
        _registry.SchemaAttributeTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitElementTest(ElementTest node) =>
        _registry.ElementTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSchemaElementTest(SchemaElementTest node) =>
        _registry.SchemaElementTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAtomicType(AtomicType node) =>
        _registry.AtomicTypeLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAnyItemType(AnyItemType node) =>
        _registry.AnyItemTypeLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitKindItemType(KindItemType node) =>
        _registry.KindItemTypeLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitLetExpression(LetExpression node) =>
        _registry.LetExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSimpleMapExpression(SimpleMapExpression node) =>
        _registry.SimpleMapExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitStringConcatExpression(StringConcatExpression node) =>
        _registry.StringConcatExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitArgumentPlaceholder(ArgumentPlaceholder node) =>
        _registry.ArgumentPlaceholderLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitNamespaceNodeTest(NamespaceNodeTest node) =>
        _registry.NamespaceNodeTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAnyFunctionTest(AnyFunctionTest node) =>
        _registry.AnyFunctionTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitNamedFunctionReference(NamedFunctionReference node) =>
        _registry.NamedFunctionReferenceLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitDynamicFunctionCall(DynamicFunctionCall node) =>
        _registry.DynamicFunctionCallLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitFunctionParameter(FunctionParameter node) =>
        _registry.FunctionParameterLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitInlineFunctionExpression(InlineFunctionExpression node) =>
        _registry.InlineFunctionExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitTypedFunctionTest(TypedFunctionTest node) =>
        _registry.TypedFunctionTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitParenthesizedItemType(ParenthesizedItemType node) =>
        _registry.ParenthesizedItemTypeLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitMapEntry(MapEntry node) => _registry.MapEntryLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitMapConstructor(MapConstructor node) =>
        _registry.MapConstructorLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitSquareArrayConstructor(SquareArrayConstructor node) =>
        _registry.SquareArrayConstructorLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitCurlyArrayConstructor(CurlyArrayConstructor node) =>
        _registry.CurlyArrayConstructorLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitLookupExpression(LookupExpression node) =>
        _registry.LookupExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitArrowExpression(ArrowExpression node) =>
        _registry.ArrowExpressionLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAnyMapTest(AnyMapTest node) =>
        _registry.AnyMapTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitTypedMapTest(TypedMapTest node) =>
        _registry.TypedMapTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitAnyArrayTest(AnyArrayTest node) =>
        _registry.AnyArrayTestLowering?.Invoke(node, this);

    /// <inheritdoc />
    public override ExecutableNode? VisitTypedArrayTest(TypedArrayTest node) =>
        _registry.TypedArrayTestLowering?.Invoke(node, this);
}
