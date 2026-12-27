namespace NetEvolve.Schemas.XQuery.Compilation;

using System.Runtime.InteropServices;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>The result of compiling a query: the program, or the diagnostic of the static error.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct XQueryProgramCompileResult
{
    /// <summary>Initializes a new instance of the <see cref="XQueryProgramCompileResult"/> struct.</summary>
    /// <param name="program">The program, <see langword="null"/> when compiling failed.</param>
    /// <param name="diagnostic">The diagnostic when compiling failed.</param>
    public XQueryProgramCompileResult(XQueryProgram? program, XPathDiagnostic diagnostic)
    {
        Program = program;
        Diagnostic = diagnostic;
    }

    /// <summary>Gets a value indicating whether the query compiled.</summary>
    public bool Success => Program is not null;

    /// <summary>Gets the program, <see langword="null"/> when compiling failed.</summary>
    public XQueryProgram? Program { get; }

    /// <summary>Gets the diagnostic when compiling failed.</summary>
    public XPathDiagnostic Diagnostic { get; }
}
