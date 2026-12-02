namespace NetEvolve.Schemas.Xml.Dtd.Validation.Notations;

using NetEvolve.Schemas.Xml.Dtd.Validation.Attributes;

/// <summary>A NOTATION attribute definition as the step needs it at a start tag: its name and the set of its notations.</summary>
internal sealed class NotationAttribute
{
    /// <summary>Initializes a new instance of the <see cref="NotationAttribute"/> class.</summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="notations">The notation names of the list.</param>
    internal NotationAttribute(string name, DtdTokenSet notations)
    {
        Name = name;
        Notations = notations;
    }

    /// <summary>Gets the attribute name.</summary>
    internal string Name { get; }

    /// <summary>Gets the set of the notation names of the list.</summary>
    internal DtdTokenSet Notations { get; }
}
