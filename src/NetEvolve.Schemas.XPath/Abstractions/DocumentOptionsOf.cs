namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>The function whose option map <see cref="DocumentLoadOptionReader"/> reads; each one has its own set of keys.</summary>
internal enum DocumentOptionsOf
{
    /// <summary><c>fn:doc</c> and <c>fn:doc-available</c>.</summary>
    Doc,

    /// <summary><c>document()</c>, which also knows <c>base-uri</c> and <c>schema</c>.</summary>
    Document,

    /// <summary><c>fn:parse-xml</c>: the options of <c>fn:doc</c> and <c>base-uri</c>.</summary>
    ParseXml,

    /// <summary><c>fn:parse-xml-fragment</c>: <c>base-uri</c>, <c>strip-space</c>, and <c>retain-location</c> only.</summary>
    ParseXmlFragment,
}
