namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of the item type and record declarations (XQuery 4.0 draft, appendix "Static Errors").</summary>
internal static class TypeErrorCodes
{
    /// <summary>XQST0045: the name of a declared type is in a namespace that the language reserves.</summary>
    public const string ReservedNamespace = "XQST0045";

    /// <summary>XQST0021: a labeled record type has two fields of one name.</summary>
    public const string DuplicateField = "XQST0021";

    /// <summary>XPST0021: a labeled record type redeclares an inherited field that is not fixed in both the base type and the derived one.</summary>
    public const string RedeclaredField = "XPST0021";

    /// <summary>XQST0155: a labeled record type extends something that is no labeled record type or itself, or redeclares a fixed field with a type that is no subtype.</summary>
    public const string BadBase = "XQST0155";

    /// <summary>XQST0048: a public type of a library module is not in the target namespace of the module.</summary>
    public const string OutsideTargetNamespace = "XQST0048";

    /// <summary>XQST0140: a declared item type refers to itself, directly or through other declared item types, without passing through a labeled record type.</summary>
    public const string Cycle = "XQST0140";

    /// <summary>XQST0146: two declared types of one static context have the same name.</summary>
    public const string DuplicateName = "XQST0146";

    /// <summary>
    /// Creates the static error for a code. The catalog of the package lists the codes of XQuery 1.0, so the codes that only the later levels have are built
    /// here, with the same diagnostic shape as <c>XQueryErrors.CreateException</c>.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="message">The message.</param>
    /// <param name="offset">The offset in the query text.</param>
    /// <param name="length">The number of characters.</param>
    /// <returns>The exception.</returns>
    public static XPathException Create(string code, string message, int offset, int length) =>
        new(new XPathDiagnostic(new XPathErrorCode(code), XPathErrorKind.Static, message, offset, length));
}
