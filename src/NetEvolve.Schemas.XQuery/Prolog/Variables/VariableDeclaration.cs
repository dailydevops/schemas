namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The declaration <c>declare variable $v as T := E;</c>, <c>declare variable $v as T external;</c> (XQuery 1.0, section 4.14), or, from XQuery 3.0 on,
/// <c>declare variable $v as T external := E;</c>, which gives an external variable a default value. It belongs to the second part of the prolog.
/// </summary>
internal class VariableDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="VariableDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="name">The name of the variable as written; its prefix is resolved against the namespaces of the prolog.</param>
    /// <param name="type">The declared sequence type, <see langword="null"/> when the declaration has none.</param>
    /// <param name="initializer">The initializing expression, or the default value of an external variable; <see langword="null"/> for an external variable without a default value.</param>
    /// <param name="isExternal">Whether the host may supply the value.</param>
    /// <param name="annotations">The annotations in front of <c>variable</c> (XQuery 3.0), none when it has none.</param>
    public VariableDeclaration(
        SourceSpan location,
        QualifiedName name,
        SequenceType? type,
        Expression? initializer,
        bool isExternal,
        IReadOnlyList<Annotation>? annotations = null
    )
        : base(location)
    {
        Annotations = annotations ?? [];
        Name = name;
        Type = type;
        Initializer = initializer;
        IsExternal = isExternal;
    }

    /// <summary>Gets the annotations in front of <c>variable</c> (XQuery 3.0), empty when it has none.</summary>
    public IReadOnlyList<Annotation> Annotations { get; }

    /// <summary>Gets the name of the variable as written.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the declared sequence type, <see langword="null"/> when the declaration has none.</summary>
    public SequenceType? Type { get; }

    /// <summary>Gets the initializing expression, or the default value of an external variable; <see langword="null"/> for an external variable without a default value.</summary>
    public Expression? Initializer { get; }

    /// <summary>Gets a value indicating whether the value comes from the dynamic context of the caller when the host supplies one.</summary>
    public bool IsExternal { get; }
}
