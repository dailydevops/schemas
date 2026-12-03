namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The serialization error codes of <c>fn:serialize</c> (XSLT and XQuery Serialization 3.1), defined here like those of <see cref="Delta3Errors"/>.</summary>
internal static class SerializeErrors
{
    /// <summary>An item cannot be serialized with the method: an attribute, namespace, map, or function item.</summary>
    internal static readonly XPathErrorCode SENR0001 = new("SENR0001");

    /// <summary>The method is not supported.</summary>
    internal static readonly XPathErrorCode SESU0013 = new("SESU0013");

    /// <summary>A serialization parameter is invalid.</summary>
    internal static readonly XPathErrorCode SEPM0016 = new("SEPM0016");

    /// <summary>Builds the exception for <see cref="SENR0001"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException NotSerializable() => Create(SENR0001, "The item cannot be serialized.");

    /// <summary>Builds the exception for <see cref="SESU0013"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException UnsupportedMethod() =>
        Create(SESU0013, "Only the xml, text, xhtml, and html serialization methods are supported.");

    /// <summary>Builds the exception for <see cref="SEPM0016"/>.</summary>
    /// <returns>The exception to throw.</returns>
    internal static XPathException InvalidParameter() => Create(SEPM0016, "A serialization parameter is invalid.");

    private static XPathException Create(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));
}
