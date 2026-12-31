namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>What the schema says about the content of an element or attribute node.</summary>
internal enum XdmContentKind
{
    /// <summary>The node has a simple type: an attribute, or an element of a simple type.</summary>
    SimpleType,

    /// <summary>The element has a complex type with the content type <c>empty</c>.</summary>
    Empty,

    /// <summary>The element has a complex type with simple content.</summary>
    SimpleContent,

    /// <summary>The element has a complex type with element-only content.</summary>
    ElementOnly,

    /// <summary>The element has a complex type with mixed content.</summary>
    Mixed,
}
