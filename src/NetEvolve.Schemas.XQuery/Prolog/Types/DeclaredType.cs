namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Prolog.Types.Records;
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

    /// <summary>Gets the declaration as a labeled record declaration, <see langword="null"/> for another kind.</summary>
    public RecordDeclaration? Record => Declaration as RecordDeclaration;

    /// <summary>Gets or sets the record type that the declaration made, <see langword="null"/> until it is first needed; one instance is the identity of the type.</summary>
    public LabeledRecordType? Built { get; set; }

    /// <summary>Gets or sets a value indicating whether the record type is being built, which a base type that leads back to it would find out.</summary>
    public bool Building { get; set; }

    /// <summary>Gets the expressions of the fields and of the constraint of the record type, which compile with the module.</summary>
    public List<RecordExpression> Expressions { get; } = [];

    /// <summary>Gets the constructor functions of the record type by the number of arguments.</summary>
    public Dictionary<int, RecordConstructor> Constructors { get; } = [];

    /// <summary>Gets or sets the constructor function of an item type that is a generalized atomic type, <see langword="null"/> until it is first needed or when the type has none.</summary>
    public TypedConstructorFunction? AtomicConstructor { get; set; }

    /// <summary>Gets or sets a value indicating whether <see cref="AtomicConstructor"/> was looked up.</summary>
    public bool AtomicConstructorKnown { get; set; }
}
