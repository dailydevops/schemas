namespace NetEvolve.Schemas.XPath.Functions.Csv;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of the CSV functions (Functions and Operators 4.0).</summary>
internal static class CsvErrors
{
    private static readonly XPathErrorCode FOCV0001 = new("FOCV0001");
    private static readonly XPathErrorCode FOCV0002 = new("FOCV0002");
    private static readonly XPathErrorCode FOCV0004 = new("FOCV0004");

    internal static XPathException Quoting() =>
        Create(FOCV0001, "A quoted field of the CSV input is not closed correctly.");

    internal static XPathException InvalidOption() =>
        Create(FOCV0002, "A CSV delimiter option is not one character other than a newline, or two options share it.");

    internal static XPathException UnknownColumn() => Create(FOCV0004, "The string is not a known CSV column name.");

    private static XPathException Create(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));
}
