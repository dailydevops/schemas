namespace NetEvolve.Schemas.XPath.Functions.Numerics;

/// <summary>The names of the rounding modes of <c>fn:round</c>, which are the members of the enumeration type of its third parameter.</summary>
internal static class NumericRoundingModes
{
    /// <summary>Reads the name of a mode.</summary>
    /// <param name="name">The name; the comparison is case-sensitive.</param>
    /// <param name="mode">The mode when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the name is one of the nine modes.</returns>
    public static bool TryParse(string name, out NumericRoundingMode mode)
    {
        switch (name)
        {
            case "floor":
                mode = NumericRoundingMode.Floor;
                return true;
            case "ceiling":
                mode = NumericRoundingMode.Ceiling;
                return true;
            case "toward-zero":
                mode = NumericRoundingMode.TowardZero;
                return true;
            case "away-from-zero":
                mode = NumericRoundingMode.AwayFromZero;
                return true;
            case "half-to-floor":
                mode = NumericRoundingMode.HalfToFloor;
                return true;
            case "half-to-ceiling":
                mode = NumericRoundingMode.HalfToCeiling;
                return true;
            case "half-toward-zero":
                mode = NumericRoundingMode.HalfTowardZero;
                return true;
            case "half-away-from-zero":
                mode = NumericRoundingMode.HalfAwayFromZero;
                return true;
            case "half-to-even":
                mode = NumericRoundingMode.HalfToEven;
                return true;
            default:
                mode = NumericRoundingMode.HalfToCeiling;
                return false;
        }
    }
}
