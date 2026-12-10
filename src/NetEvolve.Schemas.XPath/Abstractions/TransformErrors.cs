namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of <c>fn:transform</c> (Functions and Operators 3.1, 16.6), defined here like those of the other function groups; the provider of the host raises them.</summary>
internal static class TransformErrors
{
    /// <summary>No XSLT processor is available.</summary>
    internal static readonly XPathErrorCode FOXT0001 = new("FOXT0001");

    /// <summary>The options are invalid.</summary>
    internal static readonly XPathErrorCode FOXT0002 = new("FOXT0002");

    /// <summary>The transformation failed.</summary>
    internal static readonly XPathErrorCode FOXT0003 = new("FOXT0003");

    /// <summary>Builds the exception for <see cref="FOXT0001"/> when a requested property is not met.</summary>
    internal static XPathException NoProcessor(string property) =>
        Create(FOXT0001, $"No XSLT processor offers the requested property '{property}'.");

    /// <summary>Builds the exception for <see cref="FOXT0001"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException NoProcessor() =>
        Create(FOXT0001, "No XSLT processor is available: the host registered no transform provider.");

    /// <summary>Builds the exception for <see cref="FOXT0002"/>.</summary>
    /// <param name="message">The reason.</param>
    /// <returns>The exception to throw.</returns>
    internal static XPathException InvalidOptions(string message) => Create(FOXT0002, message);

    /// <summary>Builds the XPTY0004 exception for an option value of the wrong type.</summary>
    /// <param name="message">The reason.</param>
    /// <returns>The exception to throw.</returns>
    internal static XPathException WrongType(string message) => Create(new XPathErrorCode("XPTY0004"), message);

    /// <summary>Builds the exception for <see cref="FOXT0003"/>.</summary>
    /// <param name="message">The reason.</param>
    /// <returns>The exception to throw.</returns>
    internal static XPathException Failed(string message) => Create(FOXT0003, message);

    /// <summary>Builds an exception for a static error of the stylesheet, which keeps its XSLT error code.</summary>
    /// <param name="code">The XSLT error code.</param>
    /// <param name="message">The reason.</param>
    /// <returns>The exception to throw.</returns>
    internal static XPathException Failed(string code, string message) => Create(new XPathErrorCode(code), message);

    private static XPathException Create(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));
}
