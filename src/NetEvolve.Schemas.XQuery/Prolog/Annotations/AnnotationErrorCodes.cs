namespace NetEvolve.Schemas.XQuery.Prolog.Annotations;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of annotations (XQuery 3.0, appendix F).</summary>
internal static class AnnotationErrorCodes
{
    /// <summary>XQST0045: an annotation is in the namespace of <c>xml</c>, <c>xs</c>, <c>xsi</c>, <c>fn</c>, <c>math</c>, or the annotations of the language, and is not <c>%public</c> or <c>%private</c>.</summary>
    public const string ReservedNamespace = "XQST0045";

    /// <summary>XQST0106: a function declaration holds more than one of <c>%public</c> and <c>%private</c>.</summary>
    public const string FunctionVisibility = "XQST0106";

    /// <summary>XQST0116: a variable declaration holds more than one of <c>%public</c> and <c>%private</c>.</summary>
    public const string VariableVisibility = "XQST0116";

    /// <summary>XQST0125: an inline function holds <c>%public</c> or <c>%private</c>.</summary>
    public const string InlineVisibility = "XQST0125";

    /// <summary>
    /// Creates the static error for a code. The catalog of the package lists the codes of XQuery 1.0, so the codes that only XQuery 3.0 has are built here, with
    /// the same diagnostic shape as <c>XQueryErrors.CreateException</c>.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="message">The message.</param>
    /// <param name="offset">The offset in the query text.</param>
    /// <param name="length">The number of characters.</param>
    /// <returns>The exception.</returns>
    public static XPathException Create(string code, string message, int offset, int length) =>
        new(new XPathDiagnostic(new XPathErrorCode(code), XPathErrorKind.Static, message, offset, length));
}
