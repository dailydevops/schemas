namespace NetEvolve.Schemas.Xml.Datatypes.Uri;

/// <summary>How strictly the lexical form of <c>anyURI</c> is checked.</summary>
public enum AnyUriGrammar
{
    /// <summary>Every string of XML <c>Char</c> is accepted; no URI or IRI grammar is applied.</summary>
    Lax = 0,

    /// <summary>The form must match the grammar of the <see cref="AnyUriBasis"/>. Checked as RFC 3987 <c>IRI-reference</c> in XSD 1.1 and as RFC 2396 <c>URI-reference</c> in XSD 1.0.</summary>
    Strict = 1,
}
