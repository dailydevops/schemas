namespace NetEvolve.Schemas.XPath.Functions.Binary;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of the EXPath Binary Module 4.0, in the namespace of the module (<c>http://expath.org/ns/binary</c>).</summary>
/// <remarks>
/// The error codes <c>bin:octet-out-of-range</c> and <c>bin:unknown-significance-order</c> of version 1.0 are gone in 4.0: an octet that is out of range and an
/// <c>$order</c> that is not in the enumeration are type errors (XPTY0004).
/// </remarks>
internal static class BinaryErrors
{
    /// <summary>The namespace of the module and of its error codes.</summary>
    internal const string Namespace = "http://expath.org/ns/binary";

    private static readonly XPathErrorCode DifferingLengthArguments = new(Namespace, "differing-length-arguments");
    private static readonly XPathErrorCode IndexOutOfRange = new(Namespace, "index-out-of-range");
    private static readonly XPathErrorCode IntegerTooLarge = new(Namespace, "integer-too-large");
    private static readonly XPathErrorCode NegativeSize = new(Namespace, "negative-size");
    private static readonly XPathErrorCode NonNumericCharacter = new(Namespace, "non-numeric-character");
    private static readonly XPathErrorCode UnknownEncoding = new(Namespace, "unknown-encoding");
    private static readonly XPathErrorCode ConversionError = new(Namespace, "conversion-error");

    /// <summary>The two arguments of a bitwise operation differ in length.</summary>
    internal static XPathException DifferingLength() =>
        Create(DifferingLengthArguments, "The two arguments of the bitwise operation have different lengths.");

    /// <summary>A position or a range is outside the binary value.</summary>
    internal static XPathException OutOfRange() =>
        Create(IndexOutOfRange, "The offset, the size, or the index is outside the binary value.");

    /// <summary>The size of an integer to unpack is above the maximum.</summary>
    internal static XPathException TooLarge() =>
        Create(IntegerTooLarge, "The size of the integer to unpack is above the maximum.");

    /// <summary>A size, a count, or a padding length is negative.</summary>
    internal static XPathException Negative() => Create(NegativeSize, "The size or the count is negative.");

    /// <summary>A character of a numeric constructor string is not a digit of the radix.</summary>
    internal static XPathException NonNumeric() =>
        Create(NonNumericCharacter, "The string contains a character that is not a digit of the radix.");

    /// <summary>The name of an encoding is not supported.</summary>
    internal static XPathException Unknown() => Create(UnknownEncoding, "The encoding is not supported.");

    /// <summary>A string or a Base64url form cannot be converted.</summary>
    internal static XPathException Conversion(string message) => Create(ConversionError, message);

    private static XPathException Create(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));
}
