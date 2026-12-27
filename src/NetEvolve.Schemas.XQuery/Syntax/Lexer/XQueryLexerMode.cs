namespace NetEvolve.Schemas.XQuery.Syntax.Lexer;

/// <summary>A state of the XQuery lexer (XQuery 1.0, appendix A.2.2): the XPath lexer reads only the operator state.</summary>
internal enum XQueryLexerMode
{
    /// <summary>Expression text, read by the XPath lexer.</summary>
    Operator = 0,

    /// <summary>The start tag of a direct element constructor, after <c>&lt;name</c>.</summary>
    StartTag,

    /// <summary>The end tag of a direct element constructor, after <c>&lt;/</c>.</summary>
    EndTag,

    /// <summary>The content of a direct element constructor.</summary>
    ElementContent,

    /// <summary>The value of an attribute delimited by a quotation mark.</summary>
    QuotAttributeValue,

    /// <summary>The value of an attribute delimited by an apostrophe.</summary>
    AposAttributeValue,
}
