namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>function(types) as type</c> (production TypedFunctionTest, XPath 3.0).</summary>
internal sealed class TypedFunctionTest : ItemType
{
    /// <summary>Initializes a new instance of the <see cref="TypedFunctionTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="parameterTypes">Gets the parameter types.</param>
    /// <param name="returnType">Gets the return type.</param>
    /// <param name="annotations">The annotation assertions in front of the test (XQuery 3.0), none when it has none.</param>
    /// <param name="parameterNames">The names of the parameters (XPath 4.0), one entry per parameter, <see langword="null"/> for an unnamed one; <see langword="null"/> when no parameter has a name.</param>
    public TypedFunctionTest(
        SourceSpan location,
        IReadOnlyList<SequenceType> parameterTypes,
        SequenceType returnType,
        IReadOnlyList<QualifiedName?>? parameterNames = null,
        IReadOnlyList<Annotation>? annotations = null
    )
        : base(location)
    {
        Annotations = annotations ?? [];
        ParameterTypes = NodeList.Copy(parameterTypes);
        ReturnType = returnType;
        ParameterNames = parameterNames is null ? null : [.. parameterNames];
    }

    /// <summary>Gets the annotation assertions in front of the test (XQuery 3.0), empty when it has none.</summary>
    public IReadOnlyList<Annotation> Annotations { get; }

    /// <summary>Gets the parameter names (XPath 4.0), one entry per parameter with <see langword="null"/> for an unnamed one, or <see langword="null"/> when no parameter has a name. The names do not take part in matching.</summary>
    public IReadOnlyList<QualifiedName?>? ParameterNames { get; }

    /// <summary>Gets the parameter types.</summary>
    public IReadOnlyList<SequenceType> ParameterTypes { get; }

    /// <summary>Gets the return type.</summary>
    public SequenceType ReturnType { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            for (var i = 0; i < ParameterTypes.Count; i++)
            {
                if (ParameterNames?[i] is { } name)
                {
                    children.Add(name);
                }

                children.Add(ParameterTypes[i]);
            }

            children.Add(ReturnType);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitTypedFunctionTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitTypedFunctionTest(this);
}
