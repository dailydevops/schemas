namespace NetEvolve.Schemas.XPath.Functions.Html;

/// <summary>The states that the tree construction sets for the tokenizer.</summary>
internal enum HtmlTokenizerState
{
    /// <summary>The data state.</summary>
    Data,

    /// <summary>The RCDATA states: <c>title</c> and <c>textarea</c>.</summary>
    RcData,

    /// <summary>The RAWTEXT states: <c>style</c>, <c>xmp</c>, <c>iframe</c>, <c>noembed</c>, <c>noframes</c>.</summary>
    RawText,

    /// <summary>The script data state.</summary>
    ScriptData,

    /// <summary>The PLAINTEXT state.</summary>
    Plaintext,
}
