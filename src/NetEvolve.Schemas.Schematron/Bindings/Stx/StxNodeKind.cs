namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

/// <summary>The kind of a streamed node.</summary>
internal enum StxNodeKind
{
    /// <summary>An element.</summary>
    Element,

    /// <summary>An attribute.</summary>
    Attribute,

    /// <summary>A text node that is not CDATA.</summary>
    Text,

    /// <summary>A CDATA section.</summary>
    Cdata,

    /// <summary>A comment.</summary>
    Comment,

    /// <summary>A processing instruction; <see cref="StxNodeEvent.LocalName"/> is its target.</summary>
    ProcessingInstruction,
}
