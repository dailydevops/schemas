namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// A labeled record type with its base merged in (XSLT 4.0 draft, "Extending Record Types"): the fields of the base record type followed
/// by the own fields, where a redeclared fixed field stands in the place of the base field, and the nominal type of the XPath package that
/// the sequence types of the stylesheet match against.
/// </summary>
internal sealed class XsltRecordInfo
{
    internal XsltRecordInfo(
        XsltRecordTypeDeclaration declaration,
        IReadOnlyList<XsltRecordField> fields,
        LabeledRecordType type,
        IReadOnlyList<(XsltRecordExpression Expression, bool Constraint)> expressions,
        IReadOnlyList<(XsltRecordField Own, XsltRecordField Base)> redeclarations
    )
    {
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(expressions);
        ArgumentNullException.ThrowIfNull(redeclarations);

        Declaration = declaration;
        Fields = fields;
        Type = type;
        Expressions = expressions;
        Redeclarations = redeclarations;
    }

    /// <summary>Gets the declaration.</summary>
    internal XsltRecordTypeDeclaration Declaration { get; }

    /// <summary>Gets the fields in order, those of the base first.</summary>
    internal IReadOnlyList<XsltRecordField> Fields { get; }

    /// <summary>Gets the labeled record type; its identity is the identity of the declaration.</summary>
    internal LabeledRecordType Type { get; }

    /// <summary>Gets the initial values and the constraint that this declaration wrote itself, which the compile of the declaration compiles.</summary>
    internal IReadOnlyList<(XsltRecordExpression Expression, bool Constraint)> Expressions { get; }

    /// <summary>Gets the fixed fields that this declaration redeclares, each with the base field that it replaces.</summary>
    internal IReadOnlyList<(XsltRecordField Own, XsltRecordField Base)> Redeclarations { get; }
}
