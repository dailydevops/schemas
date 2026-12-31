namespace NetEvolve.Schemas.XPath.Functions.Html;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>
/// The HTML parser behind <c>fn:parse-html</c> and <c>fn:html-doc</c>: the tokenizer and the tree construction of the HTML Living Standard,
/// written for this library (no dependency), and the mapping of the result to the XDM tree. The input is never used to reach a resource: a
/// <c>link</c>, <c>script</c>, <c>img</c>, <c>iframe</c>, or <see langword="base"/> element is an element like any other, nothing is fetched, and no
/// script runs.
/// </summary>
internal static class HtmlParser
{
    /// <summary>Parses the text of a document.</summary>
    /// <param name="text">The text.</param>
    /// <param name="failOnError">Whether a parse error is a dynamic error.</param>
    /// <param name="limits">The budgets of the evaluation; the text is refused when it is longer than <see cref="XPathLimits.MaxStringLength"/>.</param>
    /// <param name="cancellation">A token to cancel the parse.</param>
    /// <returns>The XDM tree.</returns>
    /// <exception cref="Errors.XPathException">The content has a parse error and <paramref name="failOnError"/> is set, or breaks a limit (FODC0011), or the text is longer than the string budget.</exception>
    internal static XmlDocumentTree Parse(
        string text,
        bool failOnError,
        XPathLimits limits,
        CancellationToken cancellation
    )
    {
        cancellation.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > limits.MaxStringLength)
        {
            throw XPathLimitErrors.StringLength(limits.MaxStringLength, default);
        }

        var errors = new HtmlParseErrors();
        var tokenizer = new HtmlTokenizer(text, errors);
        var document = new HtmlTreeBuilder(tokenizer, errors, cancellation).Parse();
        var xml = HtmlXmlWriter.Write(document, out var escapedNames);
        if (failOnError && (errors.First is not null || escapedNames))
        {
            throw HtmlErrors.NotWellFormed(errors.First ?? "a name that XML cannot hold");
        }

        try
        {
            return XmlDocumentLoader.LoadFromMemory(xml.AsMemory(), XmlReaderOptions.Default);
        }
        catch (XmlParseException)
        {
            throw HtmlErrors.NotWellFormed("the tree exceeds a limit of the XML tree");
        }
    }

    /// <summary>Parses the octets of a document.</summary>
    /// <param name="octets">The octets.</param>
    /// <param name="encoding">The encoding that the caller names, <see langword="null"/> for none.</param>
    /// <param name="failOnError">Whether a parse error is a dynamic error.</param>
    /// <param name="limits">The budgets of the evaluation.</param>
    /// <param name="cancellation">A token to cancel the parse.</param>
    /// <returns>The XDM tree.</returns>
    /// <exception cref="Errors.XPathException">The encoding is not supported, or see <see cref="Parse(string, bool, XPathLimits, CancellationToken)"/> (FODC0011).</exception>
    internal static XmlDocumentTree Parse(
        ReadOnlySpan<byte> octets,
        string? encoding,
        bool failOnError,
        XPathLimits limits,
        CancellationToken cancellation
    )
    {
        cancellation.ThrowIfCancellationRequested();
        if (!HtmlEncoding.TryDecode(octets, encoding, out var text))
        {
            throw HtmlErrors.NotWellFormed("the encoding is not supported");
        }

        return Parse(text, failOnError, limits, cancellation);
    }
}
