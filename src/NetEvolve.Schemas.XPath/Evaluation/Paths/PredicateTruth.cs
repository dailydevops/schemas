namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The truth value of a predicate (XPath 2.0, 3.2.2).</summary>
internal static class PredicateTruth
{
    /// <summary>Evaluates a predicate value for the item at a position.</summary>
    /// <param name="value">The value of the predicate expression.</param>
    /// <param name="position">The one-based position of the item in the sequence being filtered.</param>
    /// <returns>
    /// For a single numeric value, whether it equals the position; for every other value, the effective boolean value. A numeric value
    /// that is not an integer, and NaN, therefore never selects an item.
    /// </returns>
    /// <exception cref="XPathException">The value has no effective boolean value (FORG0006).</exception>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="position"/> is below one.</exception>
    public static bool Test(in XdmSequence value, int position) => Test(in value, position, numericSequences: false);

    /// <summary>Evaluates a predicate value for the item at a position.</summary>
    /// <param name="value">The value of the predicate expression.</param>
    /// <param name="position">The one-based position of the item in the sequence being filtered.</param>
    /// <param name="numericSequences">
    /// <see langword="true"/> under XPath 4.0, where a sequence of two or more numeric values selects the items at the positions it lists
    /// (<c>E[1 to 10]</c>); a sequence with a non-numeric item has no effective boolean value then, as before.
    /// </param>
    /// <returns>As for the overload without the flag; for a numeric sequence, whether one of its values equals the position.</returns>
    /// <exception cref="XPathException">The value has no effective boolean value (FORG0006).</exception>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="position"/> is below one.</exception>
    public static bool Test(in XdmSequence value, int position, bool numericSequences)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(position, 1);

        var count = value.Count;
        if (count == 1 && TryMatch(value[0], position, out var matches))
        {
            return matches;
        }

        if (numericSequences && count > 1)
        {
            var anyMatch = false;
            var allNumeric = true;
            for (var i = 0; i < count && allNumeric; i++)
            {
                allNumeric = TryMatch(value[i], position, out var matched);
                anyMatch |= matched;
            }

            if (allNumeric)
            {
                return anyMatch;
            }
        }

        return XPathAtomization.EffectiveBooleanValue(value);
    }

    private static bool TryMatch(in XdmItem item, int position, out bool matches)
    {
        matches = false;
        if (item.TryGetInteger(out var integer))
        {
            matches = integer == position;
            return true;
        }

        if (item.TryGetDouble(out var wide))
        {
            matches = wide == position;
            return true;
        }

        if (item.TryGetFloat(out var narrow))
        {
            matches = narrow == position;
            return true;
        }

        // The decimal family also holds integers beyond 64 bits; the comparison ignores the scale, so 1.0 equals position 1.
        if (item.TryGetDecimal(out var number))
        {
            matches = number.CompareTo(new XsdDecimal(position, 0)) == 0;
            return true;
        }

        return false;
    }
}
