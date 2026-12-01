namespace NetEvolve.Schemas.Xml.Dtd.Model;

using System;
using System.Collections.Generic;

/// <summary>An attribute definition of an attribute-list declaration (production 53).</summary>
/// <remarks>The default value is the literal as written, with references unexpanded and unnormalized; the reader expands and normalizes it when it adds the defaulted attribute to an element (XML-16).</remarks>
public sealed class DtdAttributeDefinition
{
    internal DtdAttributeDefinition(
        string name,
        DtdAttributeType type,
        IReadOnlyList<string>? values,
        DtdDefaultKind defaultKind,
        string? defaultValue,
        bool inExternalText = false,
        DocumentLocation location = default
    )
    {
        Name = name;
        Type = type;
        Values = values ?? Array.Empty<string>();
        DefaultKind = defaultKind;
        DefaultValue = defaultValue;
        InExternalText = inExternalText;
        Location = location;
    }

    /// <summary>Gets the attribute name.</summary>
    public string Name { get; }

    /// <summary>Gets the attribute type.</summary>
    public DtdAttributeType Type { get; }

    /// <summary>Gets the notation names or enumerated tokens, empty for other types.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>Gets the kind of default declaration.</summary>
    public DtdDefaultKind DefaultKind { get; }

    /// <summary>Gets the default value for <see cref="DtdDefaultKind.Fixed"/> and <see cref="DtdDefaultKind.Default"/>, otherwise <see langword="null"/>.</summary>
    public string? DefaultValue { get; }

    /// <summary>Gets a value indicating whether the definition stands in the external subset or in an external parameter entity; with <c>standalone="yes"</c> a default or a tokenized type declared there must not change the document (section 2.9).</summary>
    internal bool InExternalText { get; }

    /// <summary>Gets where the declaration was written; <see langword="default"/> when the parser did not record locations.</summary>
    internal DocumentLocation Location { get; }
}
