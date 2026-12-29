namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>Inline function expression (production InlineFunctionExpr, XPath 3.0).</summary>
internal sealed class InlineFunctionExpression : Expression
{
    private readonly string? _form;

    /// <summary>Initializes a new instance of the <see cref="InlineFunctionExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="parameters">Gets the parameters.</param>
    /// <param name="returnType">Gets the declared return type, or <see langword="null"/> when there is none.</param>
    /// <param name="body">Gets the body.</param>
    /// <param name="form">The token sequence of the expression; <see langword="null"/> when the parser did not record it.</param>
    /// <param name="annotations">The annotations in front of the function (XQuery 3.0), none when it has none.</param>
    public InlineFunctionExpression(
        SourceSpan location,
        IReadOnlyList<FunctionParameter> parameters,
        SequenceType? returnType,
        Expression body,
        string? form = null,
        IReadOnlyList<Annotation>? annotations = null
    )
        : base(location)
    {
        _form = form;
        Annotations = annotations ?? [];
        Parameters = NodeList.Copy(parameters);
        ReturnType = returnType;
        Body = body;
    }

    /// <summary>Gets the annotations in front of the function (XQuery 3.0), empty when it has none.</summary>
    public IReadOnlyList<Annotation> Annotations { get; }

    /// <summary>Gets the parameters.</summary>
    public IReadOnlyList<FunctionParameter> Parameters { get; }

    /// <summary>Gets the declared return type, or <see langword="null"/> when there is none.</summary>
    public SequenceType? ReturnType { get; }

    /// <summary>Gets the body.</summary>
    public Expression Body { get; }

    /// <summary>Gets the token sequence of the expression, which decides whether two function items have the same originating form.</summary>
    /// <returns>The token sequence; <see langword="null"/> when the parser did not record it.</returns>
    /// <remarks>A method and not a property: the characterization of the tree renders the properties of the nodes, and the token sequence is no part of the tree.</remarks>
    public string? TokenSequence() => _form;

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            children.AddRange(Parameters);
            if (ReturnType is not null)
            {
                children.Add(ReturnType);
            }

            children.Add(Body);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitInlineFunctionExpression(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitInlineFunctionExpression(this);
}
