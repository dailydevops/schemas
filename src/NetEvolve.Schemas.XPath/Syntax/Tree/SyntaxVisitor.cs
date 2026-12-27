namespace NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Visitor over the syntax tree with one method per node kind; every method does nothing unless overridden.</summary>
internal abstract class SyntaxVisitor
{
    /// <summary>Visits a <see cref="QualifiedName"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitQualifiedName(QualifiedName node) { }

    /// <summary>Visits a <see cref="SequenceExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitSequenceExpression(SequenceExpression node) { }

    /// <summary>Visits a <see cref="VariableBinding"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitVariableBinding(VariableBinding node) { }

    /// <summary>Visits a <see cref="ForExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitForExpression(ForExpression node) { }

    /// <summary>Visits a <see cref="QuantifiedExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitQuantifiedExpression(QuantifiedExpression node) { }

    /// <summary>Visits a <see cref="IfExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitIfExpression(IfExpression node) { }

    /// <summary>Visits a <see cref="LogicalExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitLogicalExpression(LogicalExpression node) { }

    /// <summary>Visits a <see cref="ComparisonExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitComparisonExpression(ComparisonExpression node) { }

    /// <summary>Visits a <see cref="RangeExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitRangeExpression(RangeExpression node) { }

    /// <summary>Visits a <see cref="ArithmeticExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitArithmeticExpression(ArithmeticExpression node) { }

    /// <summary>Visits a <see cref="SetExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitSetExpression(SetExpression node) { }

    /// <summary>Visits a <see cref="SequenceType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitSequenceType(SequenceType node) { }

    /// <summary>Visits a <see cref="SingleType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitSingleType(SingleType node) { }

    /// <summary>Visits a <see cref="InstanceOfExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitInstanceOfExpression(InstanceOfExpression node) { }

    /// <summary>Visits a <see cref="CoerceExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitCoerceExpression(CoerceExpression node) { }

    /// <summary>Visits a <see cref="TypedCastExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitTypedCastExpression(TypedCastExpression node) { }

    /// <summary>Visits a <see cref="TypedCastableExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitTypedCastableExpression(TypedCastableExpression node) { }

    /// <summary>Visits a <see cref="TreatExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitTreatExpression(TreatExpression node) { }

    /// <summary>Visits a <see cref="CastableExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitCastableExpression(CastableExpression node) { }

    /// <summary>Visits a <see cref="CastExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitCastExpression(CastExpression node) { }

    /// <summary>Visits a <see cref="UnaryExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitUnaryExpression(UnaryExpression node) { }

    /// <summary>Visits a <see cref="PathExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitPathExpression(PathExpression node) { }

    /// <summary>Visits a <see cref="AxisStep"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAxisStep(AxisStep node) { }

    /// <summary>Visits a <see cref="FilterExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitFilterExpression(FilterExpression node) { }

    /// <summary>Visits a <see cref="IntegerLiteral"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitIntegerLiteral(IntegerLiteral node) { }

    /// <summary>Visits a <see cref="DecimalLiteral"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitDecimalLiteral(DecimalLiteral node) { }

    /// <summary>Visits a <see cref="DoubleLiteral"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitDoubleLiteral(DoubleLiteral node) { }

    /// <summary>Visits a <see cref="StringLiteral"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitStringLiteral(StringLiteral node) { }

    /// <summary>Visits a <see cref="VariableReference"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitVariableReference(VariableReference node) { }

    /// <summary>Visits a <see cref="ParenthesizedExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitParenthesizedExpression(ParenthesizedExpression node) { }

    /// <summary>Visits a <see cref="ContextItemExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitContextItemExpression(ContextItemExpression node) { }

    /// <summary>Visits a <see cref="FunctionCall"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitFunctionCall(FunctionCall node) { }

    /// <summary>Visits a <see cref="NameTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitNameTest(NameTest node) { }

    /// <summary>Visits a <see cref="UnionNodeTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitUnionNodeTest(UnionNodeTest node) { }

    /// <summary>Visits a <see cref="DynamicNodeTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitDynamicNodeTest(DynamicNodeTest node) { }

    /// <summary>Visits a <see cref="AnyKindTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAnyKindTest(AnyKindTest node) { }

    /// <summary>Visits a <see cref="AnyXNodeTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAnyXNodeTest(AnyXNodeTest node) { }

    /// <summary>Visits a <see cref="JNodeType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitJNodeType(JNodeType node) { }

    /// <summary>Visits a <see cref="JNodeKindTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitJNodeKindTest(JNodeKindTest node) { }

    /// <summary>Visits a <see cref="DocumentTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitDocumentTest(DocumentTest node) { }

    /// <summary>Visits a <see cref="TextTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitTextTest(TextTest node) { }

    /// <summary>Visits a <see cref="CommentTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitCommentTest(CommentTest node) { }

    /// <summary>Visits a <see cref="ProcessingInstructionTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitProcessingInstructionTest(ProcessingInstructionTest node) { }

    /// <summary>Visits a <see cref="AttributeTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAttributeTest(AttributeTest node) { }

    /// <summary>Visits a <see cref="SchemaAttributeTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitSchemaAttributeTest(SchemaAttributeTest node) { }

    /// <summary>Visits a <see cref="ElementTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitElementTest(ElementTest node) { }

    /// <summary>Visits a <see cref="SchemaElementTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitSchemaElementTest(SchemaElementTest node) { }

    /// <summary>Visits a <see cref="AtomicType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAtomicType(AtomicType node) { }

    /// <summary>Visits a <see cref="AnyItemType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAnyItemType(AnyItemType node) { }

    /// <summary>Visits a <see cref="KindItemType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitKindItemType(KindItemType node) { }

    /// <summary>Visits a <see cref="LetExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitLetExpression(LetExpression node) { }

    /// <summary>Visits a <see cref="SimpleMapExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitSimpleMapExpression(SimpleMapExpression node) { }

    /// <summary>Visits a <see cref="StringConcatExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitStringConcatExpression(StringConcatExpression node) { }

    /// <summary>Visits a <see cref="NamespaceDeclarationsExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitNamespaceDeclarationsExpression(NamespaceDeclarationsExpression node) { }

    /// <summary>Visits a <see cref="ButWithExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitButWithExpression(ButWithExpression node) { }

    /// <summary>Visits a <see cref="OtherwiseExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitOtherwiseExpression(OtherwiseExpression node) { }

    /// <summary>Visits a <see cref="StringTemplateExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitStringTemplateExpression(StringTemplateExpression node) { }

    /// <summary>Visits a <see cref="QNameLiteral"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitQNameLiteral(QNameLiteral node) { }

    /// <summary>Visits a <see cref="ArgumentPlaceholder"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitArgumentPlaceholder(ArgumentPlaceholder node) { }

    /// <summary>Visits a <see cref="KeywordArgument"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitKeywordArgument(KeywordArgument node) { }

    /// <summary>Visits a <see cref="NamespaceNodeTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitNamespaceNodeTest(NamespaceNodeTest node) { }

    /// <summary>Visits a <see cref="AnyFunctionTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAnyFunctionTest(AnyFunctionTest node) { }

    /// <summary>Visits a <see cref="NamedFunctionReference"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitNamedFunctionReference(NamedFunctionReference node) { }

    /// <summary>Visits a <see cref="DynamicFunctionCall"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitDynamicFunctionCall(DynamicFunctionCall node) { }

    /// <summary>Visits a <see cref="FunctionParameter"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitFunctionParameter(FunctionParameter node) { }

    /// <summary>Visits a <see cref="InlineFunctionExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitInlineFunctionExpression(InlineFunctionExpression node) { }

    /// <summary>Visits a <see cref="TypedFunctionTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitTypedFunctionTest(TypedFunctionTest node) { }

    /// <summary>Visits a <see cref="ParenthesizedItemType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitParenthesizedItemType(ParenthesizedItemType node) { }

    /// <summary>Visits a <see cref="MapEntry"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitMapEntry(MapEntry node) { }

    /// <summary>Visits a <see cref="MapConstructor"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitMapConstructor(MapConstructor node) { }

    /// <summary>Visits a <see cref="ComputedNodeConstructor"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitComputedNodeConstructor(ComputedNodeConstructor node) { }

    /// <summary>Visits a <see cref="SquareArrayConstructor"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitSquareArrayConstructor(SquareArrayConstructor node) { }

    /// <summary>Visits a <see cref="CurlyArrayConstructor"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitCurlyArrayConstructor(CurlyArrayConstructor node) { }

    /// <summary>Visits a <see cref="LookupExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitLookupExpression(LookupExpression node) { }

    /// <summary>Visits a <see cref="ArrowExpression"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitArrowExpression(ArrowExpression node) { }

    /// <summary>Visits a <see cref="AnyMapTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAnyMapTest(AnyMapTest node) { }

    /// <summary>Visits a <see cref="TypedMapTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitTypedMapTest(TypedMapTest node) { }

    /// <summary>Visits a <see cref="AnyRecordTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAnyRecordTest(AnyRecordTest node) { }

    /// <summary>Visits a <see cref="TypedRecordTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitTypedRecordTest(TypedRecordTest node) { }

    /// <summary>Visits a <see cref="RecordFieldDeclaration"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitRecordFieldDeclaration(RecordFieldDeclaration node) { }

    /// <summary>Visits a <see cref="ChoiceItemType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitChoiceItemType(ChoiceItemType node) { }

    /// <summary>Visits a <see cref="EnumerationType"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitEnumerationType(EnumerationType node) { }

    /// <summary>Visits a <see cref="AnyArrayTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitAnyArrayTest(AnyArrayTest node) { }

    /// <summary>Visits a <see cref="TypedArrayTest"/>.</summary>
    /// <param name="node">The node.</param>
    public virtual void VisitTypedArrayTest(TypedArrayTest node) { }

    /// <summary>
    /// Visits a node kind this visitor does not know, such as a node of a host language that derives from
    /// <see cref="SyntaxNode"/>; the default visits the children in source order.
    /// </summary>
    /// <param name="node">The node.</param>
    public virtual void VisitExtension(SyntaxNode node)
    {
        foreach (var child in node.Children)
        {
            child.Accept(this);
        }
    }
}
