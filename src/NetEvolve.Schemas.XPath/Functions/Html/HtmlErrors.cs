namespace NetEvolve.Schemas.XPath.Functions.Html;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of the HTML functions (Functions and Operators 4.0).</summary>
internal static class HtmlErrors
{
    private static readonly XPathErrorCode FODC0011 = new("FODC0011");

    /// <summary>Builds the exception for FODC0011: the content is not a well-formed HTML document, or cannot be decoded with the encoding.</summary>
    /// <param name="reason">What is wrong.</param>
    /// <returns>The exception to throw.</returns>
    internal static XPathException NotWellFormed(string reason) =>
        new(
            new XPathDiagnostic(
                FODC0011,
                XPathErrorKind.Function,
                "The HTML content is not well formed: " + reason,
                -1,
                0
            )
        );
}
