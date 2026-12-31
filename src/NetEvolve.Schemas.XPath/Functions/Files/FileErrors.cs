namespace NetEvolve.Schemas.XPath.Functions.Files;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// The error codes of the EXPath File Module 4.0, in the namespace of the module (<c>http://expath.org/ns/file</c>), and two codes of this
/// implementation: <c>file:access-denied</c> (the host's policy refuses the access) and <c>file:limit-exceeded</c> (a budget of the policy is spent).
/// The messages never name a path, so a refusal does not reveal whether the target exists.
/// </summary>
internal static class FileErrors
{
    /// <summary>The namespace of the module and of its error codes.</summary>
    internal const string Namespace = "http://expath.org/ns/file";

    private static readonly XPathErrorCode AccessDenied = new(Namespace, "access-denied");
    private static readonly XPathErrorCode LimitExceeded = new(Namespace, "limit-exceeded");
    private static readonly XPathErrorCode NotFoundCode = new(Namespace, "not-found");
    private static readonly XPathErrorCode IoErrorCode = new(Namespace, "io-error");
    private static readonly XPathErrorCode ExistsCode = new(Namespace, "exists");
    private static readonly XPathErrorCode IsDirCode = new(Namespace, "is-dir");
    private static readonly XPathErrorCode NoDirCode = new(Namespace, "no-dir");
    private static readonly XPathErrorCode OutOfRangeCode = new(Namespace, "out-of-range");
    private static readonly XPathErrorCode UnknownEncodingCode = new(Namespace, "unknown-encoding");
    private static readonly XPathErrorCode CyclicCode = new(Namespace, "cyclic");
    private static readonly XPathErrorCode IsRelativeCode = new(Namespace, "is-relative");

    /// <summary>The host has not opted in, or the policy does not allow this access.</summary>
    internal static XPathException Denied(string reason) =>
        Create(AccessDenied, "File system access was denied: " + reason);

    /// <summary>Every failure of a write that depends on the content of a root that is not readable.</summary>
    internal static XPathException HiddenWrite() => Denied("the write is not possible.");

    /// <summary>A read, a write, or a listing is above the limit of the policy.</summary>
    internal static XPathException Limit(string what) =>
        Create(LimitExceeded, "The file access limit was exceeded: " + what);

    /// <summary>The path does not exist.</summary>
    internal static XPathException NotFound() => Create(NotFoundCode, "The path does not exist.");

    /// <summary>Any other error of the file system, or a content that cannot be decoded.</summary>
    internal static XPathException Io(string message) => Create(IoErrorCode, message);

    /// <summary>The path or a parent of it is an existing file.</summary>
    internal static XPathException Exists() => Create(ExistsCode, "The path points to an existing file.");

    /// <summary>The path points to a directory.</summary>
    internal static XPathException IsDir(string message) => Create(IsDirCode, message);

    /// <summary>The path is not a directory, or the parent directory does not exist.</summary>
    internal static XPathException NoDir(string message) => Create(NoDirCode, message);

    /// <summary>An offset or a length is out of range.</summary>
    internal static XPathException OutOfRange() => Create(OutOfRangeCode, "The offset or the length is out of range.");

    /// <summary>The encoding is not supported.</summary>
    internal static XPathException UnknownEncoding() => Create(UnknownEncodingCode, "The encoding is not supported.");

    /// <summary>A directory is copied or moved into itself or one of its descendants.</summary>
    internal static XPathException Cyclic() => Create(CyclicCode, "The target is inside the source.");

    /// <summary>The base of <c>file:resolve-path</c> is relative.</summary>
    internal static XPathException IsRelative() => Create(IsRelativeCode, "The base directory is relative.");

    private static XPathException Create(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));
}
