namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The compiled form of an <c>xsl:record-type</c> declaration (XSLT 4.0 draft, "Labeled Record Types"). The record type itself is in the
/// table of named types, which the sequence types read; the declaration carries the constructor functions that the link step adds to the
/// function table, and does nothing when executed, because a declaration produces no output.
/// </summary>
internal sealed class XsltRecordTypeDeclaration : XsltExecutable
{
    private static readonly XsltFunctionComponent[] NoConstructors = [];

    internal XsltRecordTypeDeclaration(
        XPathQName name,
        string writtenName,
        XPathQName? extends,
        bool hasConstructor,
        string visibility,
        string? where,
        IReadOnlyList<XsltRecordField> fields,
        XPathNode element
    )
    {
        ArgumentNullException.ThrowIfNull(writtenName);
        ArgumentNullException.ThrowIfNull(visibility);
        ArgumentNullException.ThrowIfNull(fields);

        Name = name;
        WrittenName = writtenName;
        Extends = extends;
        HasConstructor = hasConstructor;
        Visibility = visibility;
        Where = where;
        Fields = fields;
        Element = element;
    }

    /// <summary>Gets the expanded name.</summary>
    internal XPathQName Name { get; }

    /// <summary>Gets the name as written, for messages and for the type of the constructor.</summary>
    internal string WrittenName { get; }

    /// <summary>Gets the expanded name of the base record type, or <see langword="null"/>.</summary>
    internal XPathQName? Extends { get; }

    /// <summary>Gets a value indicating whether the declaration generates a constructor function (<c>constructor</c> is not <c>no</c>).</summary>
    internal bool HasConstructor { get; }

    /// <summary>Gets the visibility, <see langword="private"/> or <see langword="public"/>.</summary>
    internal string Visibility { get; }

    /// <summary>Gets the text of the <see langword="where"/> attribute, or <see langword="null"/>.</summary>
    internal string? Where { get; }

    /// <summary>Gets the fields declared here, in order; the fields of the base record type are not among them.</summary>
    internal IReadOnlyList<XsltRecordField> Fields { get; }

    /// <summary>Gets the declaration element.</summary>
    internal XPathNode Element { get; }

    /// <summary>Gets or sets the first slot above the local variables of the sequence constructors of the initial values, else zero.</summary>
    internal int SlotEnd { get; set; }

    /// <summary>Gets the constructor functions: one for each number of arguments that the record accepts.</summary>
    internal IReadOnlyList<XsltFunctionComponent> Constructors { get; private set; } = NoConstructors;

    /// <summary>Sets the constructor functions, which the compile builds once the table of the named types knows the merged fields.</summary>
    /// <param name="constructors">The functions.</param>
    internal void SetConstructors(IReadOnlyList<XsltFunctionComponent> constructors)
    {
        ArgumentNullException.ThrowIfNull(constructors);

        Constructors = constructors;
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
