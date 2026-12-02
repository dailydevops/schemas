namespace NetEvolve.Schemas.Xml.Datatypes.Uri;

/// <summary>How strictly the lexical form of <c>anyURI</c> is checked.</summary>
public enum AnyUriGrammar
{
    /// <summary>Every string of XML <c>Char</c> is accepted; no URI or IRI grammar is applied.</summary>
    Lax = 0,

    /// <summary>The form must match the grammar of the <see cref="AnyUriBasis"/>. Implemented for the RFC 3987 basis (XSD 1.1, #411); the RFC 2396 basis (XSD 1.0) is not supported yet (#412).</summary>
    Strict = 1,
}
