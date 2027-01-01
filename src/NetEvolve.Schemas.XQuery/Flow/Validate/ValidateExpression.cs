namespace NetEvolve.Schemas.XQuery.Flow.Validate;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A validate expression (XQuery 1.0, section 3.15): <c>validate (lax | strict | type T)? { E }</c>.</summary>
internal sealed class ValidateExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="ValidateExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="mode">The validation mode.</param>
    /// <param name="typeName">The name of the type for <see cref="ValidateMode.ByType"/>, otherwise <see langword="null"/>.</param>
    /// <param name="operand">The enclosed expression.</param>
    /// <param name="imports">The schema documents of the <c>import schema</c> declarations of the module; the list fills while the prolog is read.</param>
    public ValidateExpression(
        SourceSpan location,
        ValidateMode mode,
        QualifiedName? typeName,
        Expression operand,
        IReadOnlyList<ImportedSchemaDocument> imports
    )
        : base(location)
    {
        Imports = imports;
        Mode = mode;
        TypeName = typeName;
        Operand = operand;
    }

    /// <summary>Gets the validation mode.</summary>
    public ValidateMode Mode { get; }

    /// <summary>Gets the name of the type, <see langword="null"/> unless <see cref="Mode"/> is <see cref="ValidateMode.ByType"/>.</summary>
    public QualifiedName? TypeName { get; }

    /// <summary>Gets the schema documents of the imports of the module.</summary>
    public IReadOnlyList<ImportedSchemaDocument> Imports { get; }

    /// <summary>Gets the enclosed expression.</summary>
    public Expression Operand { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Operand];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
