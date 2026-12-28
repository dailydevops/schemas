namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The declaration <c>declare variable $v as T := E;</c> or <c>declare variable $v as T external;</c> (XQuery 1.0, section 4.14). It belongs to the
/// second part of the prolog.
/// </summary>
internal sealed class VariableDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="VariableDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="name">The name of the variable as written; its prefix is resolved against the namespaces of the prolog.</param>
    /// <param name="type">The declared sequence type, <see langword="null"/> when the declaration has none.</param>
    /// <param name="initializer">The initializing expression, <see langword="null"/> for an external variable.</param>
    /// <param name="annotations">The annotations in front of <c>variable</c> (XQuery 3.0), none when it has none.</param>
    public VariableDeclaration(
        SourceSpan location,
        QualifiedName name,
        SequenceType? type,
        Expression? initializer,
        IReadOnlyList<Annotation>? annotations = null
    )
        : base(location)
    {
        Annotations = annotations ?? [];
        Name = name;
        Type = type;
        Initializer = initializer;
    }

    /// <summary>Gets the annotations in front of <c>variable</c> (XQuery 3.0), empty when it has none.</summary>
    public IReadOnlyList<Annotation> Annotations { get; }

    /// <summary>Gets the name of the variable as written.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the declared sequence type, <see langword="null"/> when the declaration has none.</summary>
    public SequenceType? Type { get; }

    /// <summary>Gets the initializing expression, <see langword="null"/> for an external variable.</summary>
    public Expression? Initializer { get; }

    /// <summary>Gets a value indicating whether the value comes from the dynamic context of the caller.</summary>
    public bool IsExternal => Initializer is null;
}
