namespace NetEvolve.Schemas.XQuery.Prolog.Namespaces;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The declaration <c>declare default element namespace "uri";</c> or <c>declare default function namespace "uri";</c> (XQuery 1.0,
/// section 4.7).
/// </summary>
internal sealed class DefaultNamespaceDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="DefaultNamespaceDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="kind">The component that the declaration sets.</param>
    /// <param name="namespaceName">The namespace name; the empty string means no namespace.</param>
    /// <param name="isFixed"><see langword="true"/> for <c>declare fixed default</c> (XQuery 4.0).</param>
    public DefaultNamespaceDeclaration(
        SourceSpan location,
        DefaultNamespaceKind kind,
        string namespaceName,
        bool isFixed = false
    )
        : base(location)
    {
        Kind = kind;
        NamespaceName = namespaceName;
        IsFixed = isFixed;
    }

    /// <summary>Gets the component that the declaration sets.</summary>
    public DefaultNamespaceKind Kind { get; }

    /// <summary>Gets the namespace name, with its white space collapsed.</summary>
    public string NamespaceName { get; }

    /// <summary>Gets a value indicating whether the <c>xmlns</c> attribute of a direct constructor leaves the default unchanged.</summary>
    public bool IsFixed { get; }

    /// <inheritdoc/>
    public override bool IsFirstPart => true;
}
