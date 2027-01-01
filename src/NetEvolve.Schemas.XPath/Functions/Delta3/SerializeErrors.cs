namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The serialization error codes of <c>fn:serialize</c> (XSLT and XQuery Serialization 3.1), defined here like those of <see cref="Delta3Errors"/>.</summary>
internal static class SerializeErrors
{
    /// <summary>An item cannot be serialized with the method: an attribute, namespace, map, or function item.</summary>
    internal static readonly XPathErrorCode SENR0001 = new("SENR0001");

    /// <summary>The method is not supported.</summary>
    internal static readonly XPathErrorCode SESU0013 = new("SESU0013");

    /// <summary>The encoding is not supported.</summary>
    internal static readonly XPathErrorCode SESU0007 = new("SESU0007");

    /// <summary>The normalization form is not supported.</summary>
    internal static readonly XPathErrorCode SESU0011 = new("SESU0011");

    /// <summary>A character is not permitted in the markup of the version that is serialized: a control character in XML 1.0, or in a comment or a processing instruction.</summary>
    internal static readonly XPathErrorCode SERE0006 = new("SERE0006");

    /// <summary>A character cannot be represented in the encoding and has no character reference at its place.</summary>
    internal static readonly XPathErrorCode SERE0008 = new("SERE0008");

    /// <summary>A number cannot be written in the JSON grammar: NaN or an infinity.</summary>
    internal static readonly XPathErrorCode SERE0020 = new("SERE0020");

    /// <summary>A JSON object has two keys with the same string value.</summary>
    internal static readonly XPathErrorCode SERE0022 = new("SERE0022");

    /// <summary>A sequence of several items cannot be written as one JSON value.</summary>
    internal static readonly XPathErrorCode SERE0023 = new("SERE0023");

    /// <summary>The canonical form cannot be produced, or the output method has none.</summary>
    internal static readonly XPathErrorCode SERE0024 = new("SERE0024");

    /// <summary>The input of the csv method is not a CSV structure or a field cannot be cast to a string.</summary>
    internal static readonly XPathErrorCode SERE0025 = new("SERE0025");

    /// <summary>The XML declaration is omitted while the parameters ask for its <c>standalone</c> value, or for a version other than 1.0 with a <c>doctype-system</c>.</summary>
    internal static readonly XPathErrorCode SEPM0009 = new("SEPM0009");

    /// <summary>Prefixes cannot be undeclared in version 1.0.</summary>
    internal static readonly XPathErrorCode SEPM0010 = new("SEPM0010");

    /// <summary>A serialization parameter is invalid.</summary>
    internal static readonly XPathErrorCode SEPM0016 = new("SEPM0016");

    /// <summary>A serialization parameter document does not conform to the schema of <c>output:serialization-parameters</c>.</summary>
    internal static readonly XPathErrorCode SEPM0017 = new("SEPM0017");

    /// <summary>A character map of a serialization parameter document maps one character twice.</summary>
    internal static readonly XPathErrorCode SEPM0018 = new("SEPM0018");

    /// <summary>A serialization parameter document gives one parameter more than once.</summary>
    internal static readonly XPathErrorCode SEPM0019 = new("SEPM0019");

    /// <summary>Builds the exception for <see cref="SENR0001"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException NotSerializable() => Create(SENR0001, "The item cannot be serialized.");

    /// <summary>Builds the exception for <see cref="SESU0013"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException UnsupportedMethod() =>
        Create(
            SESU0013,
            "Only the xml, text, xhtml, html, json, adaptive, and csv serialization methods are supported."
        );

    /// <summary>Builds the exception for <see cref="SESU0007"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException UnsupportedEncoding() =>
        Create(SESU0007, "The serialization encoding is not supported.");

    /// <summary>Builds the exception for <see cref="SESU0011"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException UnsupportedNormalization() =>
        Create(SESU0011, "Only the normalization forms NFC, NFD, NFKC, NFKD, and none are supported.");

    /// <summary>Builds the exception for <see cref="SERE0006"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException CharacterNotPermitted() =>
        Create(SERE0006, "A control character is not permitted in the serialized markup.");

    /// <summary>Builds the exception for <see cref="SERE0008"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException NotRepresentable() =>
        Create(SERE0008, "A character cannot be represented in the serialization encoding.");

    /// <summary>Builds the exception for <see cref="SERE0020"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException NotAJsonNumber() =>
        Create(SERE0020, "NaN and the infinities cannot be written as a JSON number.");

    /// <summary>Builds the exception for <see cref="SERE0022"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException DuplicateName() =>
        Create(SERE0022, "A map has two keys with the same string value.");

    /// <summary>Builds the exception for <see cref="SERE0023"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException SequenceTooLong() =>
        Create(SERE0023, "A sequence of several items cannot be written as one JSON value.");

    /// <summary>Builds the exception for <see cref="SERE0024"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException CanonicalizationFailed() =>
        Create(SERE0024, "The result cannot be written in its canonical form.");

    /// <summary>Builds the exception for <see cref="SERE0024"/> when the output method has no canonical form.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException CanonicalNotApplicable() =>
        Create(SERE0024, "The output method has no canonical form; only the xml, xhtml, and json methods do.");

    /// <summary>Builds the exception for <see cref="SERE0025"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException NotCsvInput() =>
        Create(
            SERE0025,
            "The csv input must be a record with rows, a sequence of arrays, or a JNode that holds one, and every field must be an atomic value or a node."
        );

    /// <summary>Builds the exception for <see cref="SEPM0016"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException InvalidParameter() => Create(SEPM0016, "A serialization parameter is invalid.");

    /// <summary>Builds the exception for <see cref="SEPM0009"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException OmittedDeclarationConflict() =>
        Create(
            SEPM0009,
            "The XML declaration is omitted, but the standalone parameter, or a version other than 1.0 with a doctype-system, needs it."
        );

    /// <summary>Builds the exception for <see cref="SEPM0010"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException UndeclarePrefixesNeedsXml11() =>
        Create(SEPM0010, "The parameter undeclare-prefixes needs version 1.1 of the xml or xhtml method.");

    /// <summary>Builds the exception for <see cref="SEPM0017"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException InvalidParameterDocument() =>
        Create(SEPM0017, "The serialization parameter document does not conform to its schema.");

    /// <summary>Builds the exception for <see cref="SEPM0018"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException DuplicateCharacterMapping() =>
        Create(SEPM0018, "A character map has more than one mapping for the same character.");

    /// <summary>Builds the exception for <see cref="SEPM0019"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException DuplicateParameter() =>
        Create(SEPM0019, "A serialization parameter is given more than once.");

    private static XPathException Create(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));
}
