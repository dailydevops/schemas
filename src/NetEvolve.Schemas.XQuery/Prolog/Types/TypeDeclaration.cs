namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The declaration <c>declare %public type p:name as ItemType;</c> (XQuery 4.0 draft, "Item Type Declarations"): a name for an item type. It belongs to the second
/// part of the prolog, and the name is expanded with the namespaces of the module when the table of the module is built.
/// </summary>
internal sealed class TypeDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="TypeDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="name">The declared name as written.</param>
    /// <param name="definition">The item type that the name stands for, as a sequence type of exactly one item.</param>
    /// <param name="annotations">The annotations in front of <c>type</c>, none when it has none.</param>
    public TypeDeclaration(
        SourceSpan location,
        QualifiedName name,
        SequenceType definition,
        IReadOnlyList<Annotation> annotations
    )
        : base(location)
    {
        Name = name;
        Definition = definition;
        Annotations = annotations;
    }

    /// <summary>Gets the declared name as written.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the item type that the name stands for, with the occurrence of exactly one.</summary>
    public SequenceType Definition { get; }

    /// <summary>Gets the annotations in front of <c>type</c>.</summary>
    public IReadOnlyList<Annotation> Annotations { get; }
}
