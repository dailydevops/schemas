namespace NetEvolve.Schemas.XQuery.Api;

using System;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A static or dynamic error of a query.</summary>
public sealed class XQueryException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="XQueryException"/> class.</summary>
    public XQueryException()
        : this(string.Empty) { }

    /// <summary>Initializes a new instance of the <see cref="XQueryException"/> class.</summary>
    /// <param name="message">The message.</param>
    public XQueryException(string message)
        : base(message) => Diagnostic = ForMessage(message);

    /// <summary>Initializes a new instance of the <see cref="XQueryException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public XQueryException(string message, Exception innerException)
        : base(message, innerException) => Diagnostic = ForMessage(message);

    /// <summary>Initializes a new instance of the <see cref="XQueryException"/> class.</summary>
    /// <param name="diagnostic">The diagnostic.</param>
    public XQueryException(XPathDiagnostic diagnostic)
        : base(diagnostic.Message) => Diagnostic = diagnostic;

    internal XQueryException(XPathException exception)
        : base(exception.Diagnostic.Message, exception)
    {
        Diagnostic = exception.Diagnostic;
        ErrorObject = exception.ErrorObject;
    }

    /// <summary>Gets the error code: the local name for a W3C code, otherwise <c>{namespace}local</c>.</summary>
    public string Code => Diagnostic.Code;

    /// <summary>Gets the diagnostic.</summary>
    public XPathDiagnostic Diagnostic { get; }

    /// <summary>Gets the error object, the third argument of <c>fn:error</c>; <see langword="null"/> when there is none.</summary>
    public XdmSequence? ErrorObject { get; }

    private static XPathDiagnostic ForMessage(string message) =>
        new(default, XPathErrorKind.Engine, message ?? string.Empty, -1, 0);
}
