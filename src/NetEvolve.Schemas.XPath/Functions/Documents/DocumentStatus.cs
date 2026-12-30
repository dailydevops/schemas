namespace NetEvolve.Schemas.XPath.Functions.Documents;

/// <summary>The outcome of asking the pool for the document of a reference.</summary>
internal enum DocumentStatus
{
    /// <summary>The document is loaded or was pooled.</summary>
    Loaded,

    /// <summary>The reference is no URI reference (FODC0005).</summary>
    InvalidUri,

    /// <summary>The resource cannot be retrieved: no resolver, a refusal, a miss, a relative reference without a base, or a document that is not well formed (FODC0002).</summary>
    Unavailable,

    /// <summary>The document was retrieved and is not valid under the <c>xsd-validation</c> option (FODC0014).</summary>
    Invalid,

    /// <summary>The document needs an external resource that is not trusted: <c>trust-external</c> is not set, or the host does not allow external entities (FODC0016); XPath 4.0 only.</summary>
    NotTrusted,

    /// <summary>The document is not valid against its DTD under <c>dtd-validation</c>, or has none (FODC0007); XPath 4.0 only.</summary>
    DtdInvalid,
}
