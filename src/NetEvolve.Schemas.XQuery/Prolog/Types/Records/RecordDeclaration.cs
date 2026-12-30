namespace NetEvolve.Schemas.XQuery.Prolog.Types.Records;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The declaration <c>declare %public record p:name extends p:base (fields) where constraint;</c> (XQuery 4.0 draft, "Labeled Record Types"). It belongs to the
/// second part of the prolog; the name is expanded, and the fields are merged with those of the base type, when the table of the module is built.
/// </summary>
internal sealed class RecordDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="RecordDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="name">The declared name as written.</param>
    /// <param name="baseName">The name after <c>extends</c>, <see langword="null"/> for none.</param>
    /// <param name="fields">The fields of the declaration in order, without those of the base type.</param>
    /// <param name="constraint">The expression after <see langword="where"/>, <see langword="null"/> for none.</param>
    /// <param name="annotations">The annotations in front of <see langword="record"/>, none when it has none.</param>
    public RecordDeclaration(
        SourceSpan location,
        QualifiedName name,
        QualifiedName? baseName,
        IReadOnlyList<RecordFieldDeclaration> fields,
        Expression? constraint,
        IReadOnlyList<Annotation> annotations
    )
        : base(location)
    {
        Name = name;
        BaseName = baseName;
        Fields = fields;
        Constraint = constraint;
        Annotations = annotations;
    }

    /// <summary>Gets the declared name as written.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the name after <c>extends</c>, <see langword="null"/> for none.</summary>
    public QualifiedName? BaseName { get; }

    /// <summary>Gets the fields of the declaration in order, without those of the base type.</summary>
    public IReadOnlyList<RecordFieldDeclaration> Fields { get; }

    /// <summary>Gets the integrity constraint after <see langword="where"/>, <see langword="null"/> for none.</summary>
    public Expression? Constraint { get; }

    /// <summary>Gets the annotations in front of <see langword="record"/>.</summary>
    public IReadOnlyList<Annotation> Annotations { get; }
}
