namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>The XSD validation that a document load asks for (<c>xsd-validation</c> of <c>fn:doc</c> in XPath 4.0).</summary>
public enum XPathSchemaValidation
{
    /// <summary>The document is not validated (<c>skip</c>, the default).</summary>
    Skip = 0,

    /// <summary>The document is validated strictly (<c>strict</c>).</summary>
    Strict = 1,

    /// <summary>The document is validated laxly (<c>lax</c>).</summary>
    Lax = 2,
}
