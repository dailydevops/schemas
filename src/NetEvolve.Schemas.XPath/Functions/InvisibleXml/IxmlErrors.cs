namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of <c>fn:invisible-xml</c> (Functions and Operators 4.0) and the limit error of the library.</summary>
internal static class IxmlErrors
{
    private static readonly XPathErrorCode FOIX0001 = new("FOIX0001");
    private static readonly XPathErrorCode FOIX0002 = new("FOIX0002");

    /// <summary>The work or the size of a parse exceeds a bound of the implementation; neither the grammar nor the input is judged.</summary>
    internal static readonly XPathErrorCode LimitExceeded = new("urn:netevolve:schemas:xpath", "XP0011");

    internal static XPathException InvalidGrammar(string message) =>
        Create(FOIX0001, XPathErrorKind.Function, "The Invisible XML grammar is not valid: " + message);

    internal static XPathException ParseFailed(string message) =>
        Create(
            FOIX0002,
            XPathErrorKind.Function,
            "The input does not conform to the Invisible XML grammar: " + message
        );

    internal static XPathException Limit(string what) =>
        Create(LimitExceeded, XPathErrorKind.Engine, "The Invisible XML processing limit " + what + " was exceeded.");

    private static XPathException Create(XPathErrorCode code, XPathErrorKind kind, string message) =>
        new(new XPathDiagnostic(code, kind, message, -1, 0));
}
