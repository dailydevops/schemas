namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>One name of the table of a module: a declared item type or a labeled record type, with its visibility.</summary>
internal sealed class DeclaredType
{
    /// <summary>Initializes a new instance of the <see cref="DeclaredType"/> class.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="isPrivate">Whether the declaration is <c>%private</c>.</param>
    /// <param name="declaration">The declaration, a <see cref="TypeDeclaration"/>.</param>
    public DeclaredType(XPathQName name, bool isPrivate, PrologDeclaration declaration)
    {
        Name = name;
        IsPrivate = isPrivate;
        Declaration = declaration;
    }

    /// <summary>Gets the expanded name.</summary>
    public XPathQName Name { get; }

    /// <summary>Gets a value indicating whether the declaration is <c>%private</c>: a module that imports its module does not see it.</summary>
    public bool IsPrivate { get; }

    /// <summary>Gets the declaration.</summary>
    public PrologDeclaration Declaration { get; }

    /// <summary>Gets the declaration as an item type declaration, <see langword="null"/> for another kind.</summary>
    public TypeDeclaration? Item => Declaration as TypeDeclaration;
}
