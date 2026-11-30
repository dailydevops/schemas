namespace NetEvolve.Schemas.XPath.Functions.Strings;

/// <summary>A normalization form of <c>fn:normalize-unicode</c> (Unicode Standard Annex 15).</summary>
internal enum UnicodeNormalizationForm
{
    /// <summary>Canonical decomposition, then canonical composition.</summary>
    Nfc = 0,

    /// <summary>Canonical decomposition.</summary>
    Nfd = 1,

    /// <summary>Compatibility decomposition, then canonical composition.</summary>
    Nfkc = 2,

    /// <summary>Compatibility decomposition.</summary>
    Nfkd = 3,

    /// <summary>NFC, with a space before a leading composing character (Character Model for the World Wide Web 1.0, fully-normalized text).</summary>
    FullyNormalized = 4,
}
