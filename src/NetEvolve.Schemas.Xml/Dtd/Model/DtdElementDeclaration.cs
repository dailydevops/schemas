namespace NetEvolve.Schemas.Xml.Dtd.Model;

/// <summary>An element type declaration (production 45).</summary>
public sealed class DtdElementDeclaration
{
    internal DtdElementDeclaration(
        string name,
        DtdContentKind contentKind,
        DtdContentParticle? content,
        bool inExternalText = false,
        DocumentLocation location = default
    )
    {
        Name = name;
        ContentKind = contentKind;
        Content = content;
        InExternalText = inExternalText;
        Location = location;
    }

    /// <summary>Gets the element type name.</summary>
    public string Name { get; }

    /// <summary>Gets the kind of content.</summary>
    public DtdContentKind ContentKind { get; }

    /// <summary>Gets the content model: for mixed content a choice of the allowed names (repeated when the group ends in <c>)*</c>), for element content the particle tree, otherwise <see langword="null"/>.</summary>
    public DtdContentParticle? Content { get; }

    /// <summary>Gets a value indicating whether the declaration stands in the external subset or in an external parameter entity; with <c>standalone="yes"</c> an element with element content declared there must not contain white space (section 2.9).</summary>
    internal bool InExternalText { get; }

    /// <summary>Gets where the declaration was written; <see langword="default"/> when the parser did not record locations.</summary>
    internal DocumentLocation Location { get; }
}
