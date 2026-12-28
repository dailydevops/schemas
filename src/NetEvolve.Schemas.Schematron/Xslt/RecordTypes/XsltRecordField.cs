namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>One <c>xsl:field</c> of a labeled record type (XSLT 4.0 draft, "Labeled Record Types"): the name, the type, and the initial value.</summary>
internal sealed class XsltRecordField
{
    internal XsltRecordField(
        string name,
        string? typeText,
        bool isFixed,
        string? select,
        XPathNode element,
        XPathNode? typeElement = null,
        bool hasContent = false
    )
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        TypeText = typeText;
        IsFixed = isFixed;
        Select = select;
        Element = element;
        TypeElement = typeElement ?? element;
        HasContent = hasContent;
    }

    /// <summary>Gets the field name, an NCName.</summary>
    internal string Name { get; }

    /// <summary>Gets the text of the <see langword="as"/> attribute, or <see langword="null"/> when the field has none (<c>item()*</c>).</summary>
    internal string? TypeText { get; }

    /// <summary>Gets a value indicating whether the field is fixed: it is no constructor parameter and always has its initial value.</summary>
    internal bool IsFixed { get; }

    /// <summary>Gets the text of the <see langword="select"/> attribute, or <see langword="null"/> when the field has no initial value.</summary>
    internal string? Select { get; }

    /// <summary>Gets a value indicating whether the initial value is the sequence constructor of <see cref="Element"/>.</summary>
    internal bool HasContent { get; }

    /// <summary>Gets a value indicating whether the field has an initial value.</summary>
    internal bool HasInitialValue => Select is not null || HasContent;

    /// <summary>Gets the <c>xsl:field</c> element, whose in-scope namespaces bind the prefixes of <see cref="Select"/>.</summary>
    internal XPathNode Element { get; }

    /// <summary>Gets the element whose in-scope namespaces bind the prefixes of <see cref="TypeText"/>: the field that wrote the type, which is the base field for a redeclaration that has no type of its own.</summary>
    internal XPathNode TypeElement { get; }

    /// <summary>Gets the type text, <c>item()*</c> for a field without <see langword="as"/>.</summary>
    internal string EffectiveType => TypeText ?? "item()*";
}
