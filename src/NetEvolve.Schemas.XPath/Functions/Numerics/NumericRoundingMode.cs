namespace NetEvolve.Schemas.XPath.Functions.Numerics;

/// <summary>
/// The nine rounding modes of <c>fn:round</c> in Functions and Operators 4.0 (qt4cg/qtspecs commit f0c99407). With <c>L</c> the highest and <c>U</c> the lowest
/// multiple of ten to the power of minus the precision that is not less (<c>U</c>) or not greater (<c>L</c>) than the value, the mode picks <c>L</c> or <c>U</c>, or the
/// closest of the two with a rule for the value midway between them.
/// </summary>
internal enum NumericRoundingMode
{
    /// <summary><c>'half-to-ceiling'</c>, the default: the closest multiple, a tie toward positive infinity.</summary>
    HalfToCeiling = 0,

    /// <summary><c>'floor'</c>: <c>L</c>.</summary>
    Floor,

    /// <summary><c>'ceiling'</c>: <c>U</c>.</summary>
    Ceiling,

    /// <summary><c>'toward-zero'</c>: <c>L</c> for a positive value, otherwise <c>U</c>.</summary>
    TowardZero,

    /// <summary><c>'away-from-zero'</c>: <c>U</c> for a positive value, otherwise <c>L</c>.</summary>
    AwayFromZero,

    /// <summary><c>'half-to-floor'</c>: the closest multiple, a tie to <c>L</c>.</summary>
    HalfToFloor,

    /// <summary><c>'half-toward-zero'</c>: the closest multiple, a tie toward zero.</summary>
    HalfTowardZero,

    /// <summary><c>'half-away-from-zero'</c>: the closest multiple, a tie away from zero.</summary>
    HalfAwayFromZero,

    /// <summary><c>'half-to-even'</c>: the closest multiple, a tie to the one with an even last digit.</summary>
    HalfToEven,
}
