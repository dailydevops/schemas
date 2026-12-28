namespace NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

/// <summary>The error codes of the decimal format declaration that this package names in code (XQuery 3.0, appendix F).</summary>
internal static class DecimalFormatErrorCodes
{
    /// <summary>XQST0097: a property value is not a single character, or zero-digit is not a Unicode digit with the value zero.</summary>
    public const string InvalidValue = "XQST0097";

    /// <summary>XQST0098: properties that must differ have the same character.</summary>
    public const string IndistinctCharacters = "XQST0098";

    /// <summary>XQST0111: a prolog declares the same decimal format twice.</summary>
    public const string DuplicateFormat = "XQST0111";

    /// <summary>XQST0114: a declaration specifies the same property twice.</summary>
    public const string DuplicateProperty = "XQST0114";
}
