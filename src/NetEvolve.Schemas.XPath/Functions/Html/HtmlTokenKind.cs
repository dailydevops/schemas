namespace NetEvolve.Schemas.XPath.Functions.Html;

/// <summary>The kind of a token that the HTML tokenizer emits.</summary>
internal enum HtmlTokenKind
{
    /// <summary>A run of characters.</summary>
    Character,

    /// <summary>A start tag.</summary>
    StartTag,

    /// <summary>An end tag.</summary>
    EndTag,

    /// <summary>A comment.</summary>
    Comment,

    /// <summary>A document type declaration.</summary>
    Doctype,

    /// <summary>The end of the input.</summary>
    EndOfFile,
}
