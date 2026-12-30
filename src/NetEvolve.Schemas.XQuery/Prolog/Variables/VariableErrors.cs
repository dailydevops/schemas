namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// The codes of XQuery 3.0 that the declarations of variables and of the context item raise. The catalog of the package lists the codes of XQuery 1.0 only, so
/// these are created here; they are static (XQST) and dynamic (XQDY) errors of the language.
/// </summary>
internal static class VariableErrors
{
    /// <summary>A module declares its context item more than once (XQuery 3.0, section 4.15).</summary>
    public const string DuplicateContextItem = "XQST0099";

    /// <summary>A library module gives its context item an initial value (XQuery 3.0, section 4.15).</summary>
    public const string LibraryContextItemValue = "XQST0113";

    /// <summary>The initializers of the global variables of a module depend on each other in a cycle (XQuery 3.0, section 4.14).</summary>
    public const string DynamicCycle = "XQDY0054";

    /// <summary>Creates the exception of a code of this class.</summary>
    /// <param name="code">The code.</param>
    /// <param name="message">The message.</param>
    /// <param name="offset">The offset in the query text.</param>
    /// <param name="length">The number of characters.</param>
    /// <returns>The exception.</returns>
    public static XPathException Create(string code, string message, int offset, int length) =>
        new(
            new XPathDiagnostic(
                new XPathErrorCode(code),
                code[2] == 'D' ? XPathErrorKind.Dynamic : XPathErrorKind.Static,
                message,
                offset,
                length
            )
        );
}
