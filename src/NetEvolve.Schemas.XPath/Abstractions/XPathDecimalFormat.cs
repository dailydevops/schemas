namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// A decimal format as <c>fn:format-number</c> reads it; the defaults are those of the specification. Each of the nine character
/// properties holds exactly one Unicode code point as a string, so a character outside the Basic Multilingual Plane (a surrogate pair)
/// is possible; a value that is empty, holds more than one code point, or is a lone surrogate makes the format invalid when it is used.
/// </summary>
public sealed class XPathDecimalFormat
{
    /// <summary>Gets or sets the decimal separator.</summary>
    public string DecimalSeparator { get; set; } = ".";

    /// <summary>Gets or sets the grouping separator.</summary>
    public string GroupingSeparator { get; set; } = ",";

    /// <summary>Gets or sets the exponent separator of Functions and Operators 3.1 (4.7.1); the XSLT 2.0 rules of <c>format-number</c> do not read it.</summary>
    public string ExponentSeparator { get; set; } = "e";

    /// <summary>Gets or sets the minus sign.</summary>
    public string MinusSign { get; set; } = "-";

    /// <summary>Gets or sets the percent sign.</summary>
    public string Percent { get; set; } = "%";

    /// <summary>Gets or sets the per-mille sign.</summary>
    public string PerMille { get; set; } = "‰";

    /// <summary>Gets or sets the zero digit.</summary>
    public string ZeroDigit { get; set; } = "0";

    /// <summary>Gets or sets the digit placeholder of a picture.</summary>
    public string Digit { get; set; } = "#";

    /// <summary>Gets or sets the separator of the positive and negative sub-pictures.</summary>
    public string PatternSeparator { get; set; } = ";";

    /// <summary>Gets or sets the text of positive infinity.</summary>
    public string Infinity { get; set; } = "Infinity";

    /// <summary>Gets or sets the text of not-a-number.</summary>
    public string NaN { get; set; } = "NaN";
}
