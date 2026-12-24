namespace NetEvolve.Schemas.XPath.Formatting.Numbers;

/// <summary>The rule set that reads a picture string of <c>format-number</c>.</summary>
internal enum NumberPictureRules
{
    /// <summary>XSLT 2.0, 16.4: the zero digit is the only digit sign, no exponent separator, and the original sub-picture rules.</summary>
    Xslt20 = 0,

    /// <summary>Functions and Operators 3.1, 4.7: every digit of the family is a digit sign, the exponent separator, and the changed sub-picture rules.</summary>
    Xpath31 = 1,

    /// <summary>Functions and Operators 3.0, 4.7: the 3.1 rules without the exponent separator, so an <c>e</c> between two active characters is an error.</summary>
    Xpath30 = 2,

    /// <summary>
    /// XPath 4.0: the 3.1 rules, and a separator, percent, or per-mille property may be <c>m:r</c>, a one-character marker that the picture
    /// string uses and a rendition that the result shows; the minus sign is any string (XSLT 4.0, qtspecs issue 1048).
    /// </summary>
    Xpath40 = 3,
}
