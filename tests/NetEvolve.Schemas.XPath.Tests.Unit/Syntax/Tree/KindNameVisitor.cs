namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Tree;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Returns the node kind name for every visited node.</summary>
internal sealed class KindNameVisitor : SyntaxVisitor<string>
{
    public override string? VisitQualifiedName(QualifiedName node) => nameof(QualifiedName);

    public override string? VisitSequenceExpression(SequenceExpression node) => nameof(SequenceExpression);

    public override string? VisitVariableBinding(VariableBinding node) => nameof(VariableBinding);

    public override string? VisitForExpression(ForExpression node) => nameof(ForExpression);

    public override string? VisitQuantifiedExpression(QuantifiedExpression node) => nameof(QuantifiedExpression);

    public override string? VisitIfExpression(IfExpression node) => nameof(IfExpression);

    public override string? VisitLogicalExpression(LogicalExpression node) => nameof(LogicalExpression);

    public override string? VisitComparisonExpression(ComparisonExpression node) => nameof(ComparisonExpression);

    public override string? VisitRangeExpression(RangeExpression node) => nameof(RangeExpression);

    public override string? VisitArithmeticExpression(ArithmeticExpression node) => nameof(ArithmeticExpression);

    public override string? VisitSetExpression(SetExpression node) => nameof(SetExpression);

    public override string? VisitSequenceType(SequenceType node) => nameof(SequenceType);

    public override string? VisitSingleType(SingleType node) => nameof(SingleType);

    public override string? VisitInstanceOfExpression(InstanceOfExpression node) => nameof(InstanceOfExpression);

    public override string? VisitCoerceExpression(CoerceExpression node) => nameof(CoerceExpression);

    public override string? VisitTypedCastExpression(TypedCastExpression node) => nameof(TypedCastExpression);

    public override string? VisitTypedCastableExpression(TypedCastableExpression node) =>
        nameof(TypedCastableExpression);

    public override string? VisitTreatExpression(TreatExpression node) => nameof(TreatExpression);

    public override string? VisitCastableExpression(CastableExpression node) => nameof(CastableExpression);

    public override string? VisitCastExpression(CastExpression node) => nameof(CastExpression);

    public override string? VisitUnaryExpression(UnaryExpression node) => nameof(UnaryExpression);

    public override string? VisitPathExpression(PathExpression node) => nameof(PathExpression);

    public override string? VisitAxisStep(AxisStep node) => nameof(AxisStep);

    public override string? VisitFilterExpression(FilterExpression node) => nameof(FilterExpression);

    public override string? VisitIntegerLiteral(IntegerLiteral node) => nameof(IntegerLiteral);

    public override string? VisitDecimalLiteral(DecimalLiteral node) => nameof(DecimalLiteral);

    public override string? VisitDoubleLiteral(DoubleLiteral node) => nameof(DoubleLiteral);

    public override string? VisitStringLiteral(StringLiteral node) => nameof(StringLiteral);

    public override string? VisitVariableReference(VariableReference node) => nameof(VariableReference);

    public override string? VisitParenthesizedExpression(ParenthesizedExpression node) =>
        nameof(ParenthesizedExpression);

    public override string? VisitContextItemExpression(ContextItemExpression node) => nameof(ContextItemExpression);

    public override string? VisitFunctionCall(FunctionCall node) => nameof(FunctionCall);

    public override string? VisitNameTest(NameTest node) => nameof(NameTest);

    public override string? VisitAnyKindTest(AnyKindTest node) => nameof(AnyKindTest);

    public override string? VisitAnyXNodeTest(AnyXNodeTest node) => nameof(AnyXNodeTest);

    public override string? VisitJNodeType(JNodeType node) => nameof(JNodeType);

    public override string? VisitJNodeKindTest(JNodeKindTest node) => nameof(JNodeKindTest);

    public override string? VisitDocumentTest(DocumentTest node) => nameof(DocumentTest);

    public override string? VisitTextTest(TextTest node) => nameof(TextTest);

    public override string? VisitCommentTest(CommentTest node) => nameof(CommentTest);

    public override string? VisitProcessingInstructionTest(ProcessingInstructionTest node) =>
        nameof(ProcessingInstructionTest);

    public override string? VisitAttributeTest(AttributeTest node) => nameof(AttributeTest);

    public override string? VisitSchemaAttributeTest(SchemaAttributeTest node) => nameof(SchemaAttributeTest);

    public override string? VisitElementTest(ElementTest node) => nameof(ElementTest);

    public override string? VisitSchemaElementTest(SchemaElementTest node) => nameof(SchemaElementTest);

    public override string? VisitAtomicType(AtomicType node) => nameof(AtomicType);

    public override string? VisitAnyItemType(AnyItemType node) => nameof(AnyItemType);

    public override string? VisitKindItemType(KindItemType node) => nameof(KindItemType);

    public override string? VisitLetExpression(LetExpression node) => nameof(LetExpression);

    public override string? VisitSimpleMapExpression(SimpleMapExpression node) => nameof(SimpleMapExpression);

    public override string? VisitStringConcatExpression(StringConcatExpression node) => nameof(StringConcatExpression);

    public override string? VisitKeywordArgument(KeywordArgument node) => nameof(KeywordArgument);

    public override string? VisitButWithExpression(ButWithExpression node) => nameof(ButWithExpression);

    public override string? VisitNamespaceDeclarationsExpression(NamespaceDeclarationsExpression node) =>
        nameof(NamespaceDeclarationsExpression);

    public override string? VisitOtherwiseExpression(OtherwiseExpression node) => nameof(OtherwiseExpression);

    public override string? VisitQNameLiteral(QNameLiteral node) => nameof(QNameLiteral);

    /// <inheritdoc />
    public override string? VisitStringTemplateExpression(StringTemplateExpression node) =>
        nameof(StringTemplateExpression);

    public override string? VisitArgumentPlaceholder(ArgumentPlaceholder node) => nameof(ArgumentPlaceholder);

    public override string? VisitNamespaceNodeTest(NamespaceNodeTest node) => nameof(NamespaceNodeTest);

    public override string? VisitUnionNodeTest(UnionNodeTest node) => nameof(UnionNodeTest);

    public override string? VisitDynamicNodeTest(DynamicNodeTest node) => nameof(DynamicNodeTest);

    public override string? VisitAnyFunctionTest(AnyFunctionTest node) => nameof(AnyFunctionTest);

    public override string? VisitNamedFunctionReference(NamedFunctionReference node) => nameof(NamedFunctionReference);

    public override string? VisitDynamicFunctionCall(DynamicFunctionCall node) => nameof(DynamicFunctionCall);

    public override string? VisitFunctionParameter(FunctionParameter node) => nameof(FunctionParameter);

    public override string? VisitInlineFunctionExpression(InlineFunctionExpression node) =>
        nameof(InlineFunctionExpression);

    public override string? VisitTypedFunctionTest(TypedFunctionTest node) => nameof(TypedFunctionTest);

    public override string? VisitParenthesizedItemType(ParenthesizedItemType node) => nameof(ParenthesizedItemType);

    public override string? VisitMapEntry(MapEntry node) => nameof(MapEntry);

    public override string? VisitMapConstructor(MapConstructor node) => nameof(MapConstructor);

    public override string? VisitComputedNodeConstructor(ComputedNodeConstructor node) =>
        nameof(ComputedNodeConstructor);

    public override string? VisitSquareArrayConstructor(SquareArrayConstructor node) => nameof(SquareArrayConstructor);

    public override string? VisitCurlyArrayConstructor(CurlyArrayConstructor node) => nameof(CurlyArrayConstructor);

    public override string? VisitLookupExpression(LookupExpression node) => nameof(LookupExpression);

    public override string? VisitArrowExpression(ArrowExpression node) => nameof(ArrowExpression);

    public override string? VisitAnyMapTest(AnyMapTest node) => nameof(AnyMapTest);

    public override string? VisitTypedMapTest(TypedMapTest node) => nameof(TypedMapTest);

    public override string? VisitChoiceItemType(ChoiceItemType node) => nameof(ChoiceItemType);

    public override string? VisitEnumerationType(EnumerationType node) => nameof(EnumerationType);

    public override string? VisitAnyRecordTest(AnyRecordTest node) => nameof(AnyRecordTest);

    public override string? VisitTypedRecordTest(TypedRecordTest node) => nameof(TypedRecordTest);

    public override string? VisitRecordFieldDeclaration(RecordFieldDeclaration node) => nameof(RecordFieldDeclaration);

    public override string? VisitAnyArrayTest(AnyArrayTest node) => nameof(AnyArrayTest);

    public override string? VisitTypedArrayTest(TypedArrayTest node) => nameof(TypedArrayTest);
}
