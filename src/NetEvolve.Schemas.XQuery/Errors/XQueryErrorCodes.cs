namespace NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// The error codes this package names in code; the full list that it can raise is <see cref="XQueryErrorCatalog"/>
/// (XQuery 1.0, appendix F).
/// </summary>
internal static class XQueryErrorCodes
{
    /// <summary>XPST0003: the query is not valid against the grammar.</summary>
    public const string Syntax = "XPST0003";

    /// <summary>XQST0031: the version declaration names a version the processor does not support.</summary>
    public const string UnsupportedVersion = "XQST0031";

    /// <summary>XQST0087: the encoding name of the version declaration is not an <c>EncName</c>.</summary>
    public const string UnsupportedEncoding = "XQST0087";

    /// <summary>XQST0090: a character reference names a character that XML does not allow.</summary>
    public const string IllegalCharacterReference = "XQST0090";
}
