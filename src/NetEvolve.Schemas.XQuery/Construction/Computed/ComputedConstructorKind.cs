namespace NetEvolve.Schemas.XQuery.Construction.Computed;

/// <summary>The kind of a computed constructor (XQuery 1.0, section 3.7.3).</summary>
internal enum ComputedConstructorKind
{
    /// <summary><c>element</c> (section 3.7.3.1).</summary>
    Element,

    /// <summary><c>attribute</c> (section 3.7.3.2).</summary>
    Attribute,

    /// <summary><c>document</c> (section 3.7.3.3).</summary>
    Document,

    /// <summary><c>text</c> (section 3.7.3.4).</summary>
    Text,

    /// <summary><c>comment</c> (section 3.7.3.6).</summary>
    Comment,

    /// <summary><c>processing-instruction</c> (section 3.7.3.5).</summary>
    ProcessingInstruction,
}
