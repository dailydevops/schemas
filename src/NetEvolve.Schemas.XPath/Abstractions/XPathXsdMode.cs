namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>The validation mode of <c>fn:xsd-validator</c>.</summary>
internal enum XPathXsdMode
{
    /// <summary>The operand node must have a declaration.</summary>
    Strict,

    /// <summary>The operand node is assessed when it has a declaration.</summary>
    Lax,

    /// <summary>The operand node is assessed against the governing type.</summary>
    ByType,
}
