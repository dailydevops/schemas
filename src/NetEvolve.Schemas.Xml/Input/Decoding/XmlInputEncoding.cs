namespace NetEvolve.Schemas.Xml.Input.Decoding;

/// <summary>An encoding family detected from the first bytes (XML 1.0 Appendix F) or confirmed by the declared name.</summary>
/// <remarks>
/// Limitation: UCS-4 octet orders 2143 and 3412 (DEF-64) are detected but not decoded. EBCDIC is decoded only once the
/// declaration names one of the embedded code pages or the caller-supplied hook resolves the name; EUC-JP (#1700), Shift_JIS (#1699) and ISO-2022-JP (#1701) are embedded.
/// The ASCII-compatible row of Appendix F is reported as <see cref="Utf8"/>; the declared name later selects
/// <see cref="Iso88591"/> or <see cref="UsAscii"/>.
/// </remarks>
internal enum XmlInputEncoding
{
    /// <summary>UTF-8, also the default when nothing else is detected.</summary>
    Utf8,

    /// <summary>UTF-16, little endian.</summary>
    Utf16LittleEndian,

    /// <summary>UTF-16, big endian.</summary>
    Utf16BigEndian,

    /// <summary>UCS-4, octet order 1234 (big endian).</summary>
    Ucs4Order1234,

    /// <summary>UCS-4, octet order 4321 (little endian).</summary>
    Ucs4Order4321,

    /// <summary>UCS-4, octet order 2143. Detected only.</summary>
    Ucs4Order2143,

    /// <summary>UCS-4, octet order 3412. Detected only.</summary>
    Ucs4Order3412,

    /// <summary>EBCDIC with a code page not yet known; read as IBM037 until the declaration names the page.</summary>
    Ebcdic,

    /// <summary>ISO-8859-1, selected by the declared name only.</summary>
    Iso88591,

    /// <summary>US-ASCII, selected by the declared name only.</summary>
    UsAscii,

    /// <summary>EBCDIC code page IBM037, selected by the declared name only.</summary>
    Cp037,

    /// <summary>EBCDIC code page IBM500, selected by the declared name only.</summary>
    Cp500,

    /// <summary>EBCDIC code page IBM1047, selected by the declared name only.</summary>
    Cp1047,

    /// <summary>Shift_JIS (Microsoft code page 932 without user-defined characters), selected by the declared name only.</summary>
    ShiftJis,

    /// <summary>ISO-2022-JP (ASCII, JIS X 0201 Roman and JIS X 0208), selected by the declared name only.</summary>
    Iso2022Jp,

    /// <summary>EUC-JP (code sets 0 to 2), selected by the declared name only.</summary>
    EucJp,

    /// <summary>An encoding the caller-supplied hook resolved from the declared name.</summary>
    Custom,
}
