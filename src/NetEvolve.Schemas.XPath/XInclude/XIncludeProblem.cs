namespace NetEvolve.Schemas.XPath.XInclude;

/// <summary>A problem of the XInclude engine: the code of the host, the message, and where it was found.</summary>
/// <remarks>
/// The engine does not know the problem type of its host. A host supplies the codes through <see cref="XIncludeCodes"/> and
/// receives the problems through <see cref="IXIncludeProblemSink"/>, then converts them into its own type.
/// </remarks>
internal readonly struct XIncludeProblem
{
    internal XIncludeProblem(DiagnosticCode code, string message, DocumentLocation location)
    {
        Code = code;
        Message = message;
        Location = location;
    }

    internal DiagnosticCode Code { get; }

    internal string Message { get; }

    internal DocumentLocation Location { get; }
}
