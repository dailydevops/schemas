namespace NetEvolve.Schemas.XPath.Functions.Html;

using System.Collections.Generic;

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

/// <summary>A token of the HTML tokenizer (WHATWG HTML, 13.2.5).</summary>
internal sealed class HtmlToken
{
    /// <summary>Initializes a new instance of the <see cref="HtmlToken"/> class.</summary>
    /// <param name="kind">The kind.</param>
    internal HtmlToken(HtmlTokenKind kind) => Kind = kind;

    /// <summary>Gets the kind.</summary>
    internal HtmlTokenKind Kind { get; }

    /// <summary>Gets or sets the characters, the data of a comment, or the name of a tag or document type.</summary>
    internal string Data { get; set; } = string.Empty;

    /// <summary>Gets the attributes of a start tag, in source order, without a duplicate name.</summary>
    internal List<HtmlAttribute> Attributes { get; } = [];

    /// <summary>Gets or sets a value indicating whether a start tag is self-closing.</summary>
    internal bool SelfClosing { get; set; }

    /// <summary>Gets or sets a value indicating whether a document type declaration forces quirks mode.</summary>
    internal bool ForceQuirks { get; set; }

    /// <summary>Gets or sets the public identifier of a document type declaration, <see langword="null"/> for none.</summary>
    internal string? PublicId { get; set; }

    /// <summary>Gets or sets the system identifier of a document type declaration, <see langword="null"/> for none.</summary>
    internal string? SystemId { get; set; }

    /// <summary>Gets the value of an attribute.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The value, <see langword="null"/> when the tag has no such attribute.</returns>
    internal string? Attribute(string name)
    {
        foreach (var attribute in Attributes)
        {
            if (attribute.Name == name)
            {
                return attribute.Value;
            }
        }

        return null;
    }
}

/// <summary>Collects the parse errors of one parse: the first one is what a failure reports.</summary>
internal sealed class HtmlParseErrors
{
    /// <summary>Gets the first parse error, <see langword="null"/> when there is none.</summary>
    internal string? First { get; private set; }

    /// <summary>Records a parse error.</summary>
    /// <param name="reason">The name of the error in the specification.</param>
    internal void Report(string reason) => First ??= reason;
}
