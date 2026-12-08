namespace NetEvolve.Schemas.Xml.Model.Mutable;

/// <summary>The kind of a leaf node of a mutable element.</summary>
internal enum XmlLeafKind
{
    /// <summary>Character data.</summary>
    Text,

    /// <summary>A comment.</summary>
    Comment,

    /// <summary>A processing instruction.</summary>
    ProcessingInstruction,
}
