namespace NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>The digit layout of a scanned floating-point mantissa, in the terms of the <c>xs:decimal</c> lexical scan.</summary>
internal readonly struct FloatDigitScan
{
    internal FloatDigitScan(bool negative, int start, int total, int fraction, int first, int last)
    {
        Negative = negative;
        Start = start;
        Total = total;
        Fraction = fraction;
        First = first;
        Last = last;
    }

    /// <summary>Gets a value indicating whether the mantissa starts with a minus sign.</summary>
    internal bool Negative { get; }

    /// <summary>Gets the index of the first character after the optional sign.</summary>
    internal int Start { get; }

    /// <summary>Gets the number of digits, leading and trailing zeros included.</summary>
    internal int Total { get; }

    /// <summary>Gets the number of digits after the decimal point.</summary>
    internal int Fraction { get; }

    /// <summary>Gets the ordinal of the first nonzero digit, or -1 for a zero mantissa.</summary>
    internal int First { get; }

    /// <summary>Gets the ordinal of the last nonzero digit, or -1 for a zero mantissa.</summary>
    internal int Last { get; }

    /// <summary>Gets the number of significant digits: from the first to the last nonzero digit.</summary>
    internal int Significant => First < 0 ? 0 : Last - First + 1;

    /// <summary>Gets the number of decimal places of the last significant digit; negative when trailing zeros of the mantissa move into the exponent.</summary>
    internal int Scale => Fraction - (Total - 1 - Last);
}
