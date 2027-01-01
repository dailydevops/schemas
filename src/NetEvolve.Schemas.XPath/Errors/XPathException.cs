namespace NetEvolve.Schemas.XPath.Errors;

using System;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The exception thrown by the convenience members of the XPath API; it carries the diagnostic.</summary>
public sealed class XPathException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class.</summary>
    public XPathException()
        : this(string.Empty) { }

    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class.</summary>
    /// <param name="message">The message; the diagnostic is an engine error without a code or location.</param>
    public XPathException(string message)
        : base(message) => Diagnostic = ForMessage(message);

    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class.</summary>
    /// <param name="message">The message; the diagnostic is an engine error without a code or location.</param>
    /// <param name="innerException">The cause.</param>
    public XPathException(string message, Exception innerException)
        : base(message, innerException) => Diagnostic = ForMessage(message);

    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class.</summary>
    /// <param name="diagnostic">The diagnostic.</param>
    public XPathException(XPathDiagnostic diagnostic)
        : base(diagnostic.Message) => Diagnostic = diagnostic;

    /// <summary>Initializes a new instance of the <see cref="XPathException"/> class for a raised error with an error object.</summary>
    /// <param name="code">The error code: the local name for the standard error namespace, <c>{namespace}local</c> otherwise.</param>
    /// <param name="message">The message.</param>
    /// <param name="errorObject">The error object of <c>fn:error</c>, or <see langword="null"/> when there is none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> or <paramref name="message"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="code"/> has an empty local name.</exception>
    public XPathException(string code, string message, XdmSequence? errorObject)
        : base(message)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(message);

        var end = code.Length > 0 && code[0] == '{' ? code.AsSpan().IndexOf('}') : -1;
        var qName =
            end < 0
                ? new XPathErrorCode(code)
                : new XPathErrorCode(code.Substring(1, end - 1), code.Substring(end + 1));
        var kind = XPathErrorCodes.KindOf(qName);
        Diagnostic = new XPathDiagnostic(
            qName,
            kind == XPathErrorKind.Engine ? XPathErrorKind.Function : kind,
            message,
            -1,
            0
        );
        ErrorObject = errorObject;
    }

    /// <summary>Gets the error object that <c>fn:error</c> raised, or <see langword="null"/> when there is none.</summary>
    public XdmSequence? ErrorObject { get; }

    /// <summary>Gets the diagnostic.</summary>
    public XPathDiagnostic Diagnostic { get; }

    /// <summary>
    /// Gets the namespace prefix that <c>fn:error</c> was given with the name of the error, <see langword="null"/> when the name had none or the
    /// error was not raised by <c>fn:error</c>. It labels the name that a catch clause binds to <c>$err:code</c>; it takes no part in matching.
    /// </summary>
    internal string? CodePrefix { get; set; }

    /// <summary>
    /// Gets or sets where the query raised the error: the innermost expression that carried a position when the error passed it. It is set once and it is
    /// never part of the diagnostic, so the public surface stays as it is; a catch clause of XQuery 4.0 reads it for <c>$err:line-number</c> and its relatives.
    /// </summary>
    internal ErrorPosition? Position { get; set; }

    /// <summary>Records where the error was raised unless an inner expression did. It is meant for an exception filter, which returns <see langword="false"/>, so no frame is unwound.</summary>
    /// <param name="exception">The error.</param>
    /// <param name="source">The module the expression belongs to.</param>
    /// <param name="offset">The offset of the expression in the module.</param>
    /// <returns>Always <see langword="false"/>.</returns>
    internal static bool Stamp(XPathException exception, ErrorPositionSource source, int offset)
    {
        if (exception.Position is null)
        {
            exception.Position = source.Locate(offset);
        }

        return false;
    }

    private static XPathDiagnostic ForMessage(string message) =>
        new(default, XPathErrorKind.Engine, message ?? string.Empty, -1, 0);
}
