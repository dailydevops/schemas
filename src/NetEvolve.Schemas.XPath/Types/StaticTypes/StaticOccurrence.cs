namespace NetEvolve.Schemas.XPath.Types.StaticTypes;

/// <summary>How many items a static sequence type allows (the occurrence indicator of the Formal Semantics, 3.3, with the empty sequence as its own value).</summary>
internal enum StaticOccurrence
{
    /// <summary>No item: <c>empty-sequence()</c>.</summary>
    Zero = 0,

    /// <summary>Zero or one item: <c>?</c>.</summary>
    ZeroOrOne = 1,

    /// <summary>Exactly one item: no indicator.</summary>
    ExactlyOne = 2,

    /// <summary>Any number of items: <c>*</c>.</summary>
    ZeroOrMore = 3,

    /// <summary>At least one item: <c>+</c>.</summary>
    OneOrMore = 4,
}
