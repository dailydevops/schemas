namespace NetEvolve.Schemas.XPath.Functions.Html;

/// <summary>The kind of a node of the intermediate tree that the HTML parser builds.</summary>
internal enum HtmlNodeKind
{
    /// <summary>The document node.</summary>
    Document,

    /// <summary>An element.</summary>
    Element,

    /// <summary>A text node.</summary>
    Text,

    /// <summary>A comment.</summary>
    Comment,
}
