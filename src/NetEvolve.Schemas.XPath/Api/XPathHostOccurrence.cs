namespace NetEvolve.Schemas.XPath.Api;

/// <summary>The occurrence indicator of a declared parameter of a host function.</summary>
public enum XPathHostOccurrence
{
    /// <summary>Exactly one item; no indicator.</summary>
    ExactlyOne = 0,

    /// <summary>Zero or one item (<c>?</c>).</summary>
    ZeroOrOne = 1,

    /// <summary>Zero or more items (<c>*</c>).</summary>
    ZeroOrMore = 2,

    /// <summary>One or more items (<c>+</c>).</summary>
    OneOrMore = 3,
}
