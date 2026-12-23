namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;

/// <summary>
/// The extended grapheme cluster boundaries of Unicode Standard Annex 29 (rules GB3 to GB999, with the Indic conjunct rule GB9c in its form of Unicode 18.0, which no longer asks for a consonant before the linker), read from
/// the tables of the pinned Unicode Character Database (<see cref="GraphemeBreakTables"/>). The platform's <c>StringInfo</c> is not used: it
/// follows the Unicode version of the running runtime.
/// </summary>
/// <remarks>A surrogate code unit that is not part of a valid pair is one code point of its own, with the class of its value (Control).</remarks>
internal static class GraphemeBreak
{
    private const int CR = 1;
    private const int LF = 2;
    private const int Control = 3;
    private const int Extend = 4;
    private const int ZeroWidthJoiner = 5;
    private const int RegionalIndicator = 6;
    private const int Prepend = 7;
    private const int SpacingMark = 8;
    private const int L = 9;
    private const int V = 10;
    private const int T = 11;
    private const int LV = 12;
    private const int LVT = 13;
    private const int ClassMask = 0x0F;
    private const int ExtendedPictographic = 0x10;
    private const int ConjunctShift = 5;
    private const int ConjunctLinker = 1;
    private const int ConjunctConsonant = 2;
    private const int ConjunctExtend = 3;

    /// <summary>Gets the length, in code units, of the grapheme cluster that starts the text.</summary>
    /// <param name="text">The text; not empty.</param>
    /// <returns>The length of the first cluster.</returns>
    public static int ClusterLength(ReadOnlySpan<char> text)
    {
        var at = 0;
        var previous = Properties(CodePoints.Next(text, ref at));
        var regionalIndicators = (previous & ClassMask) == RegionalIndicator ? 1 : 0;
        var pictographic = (previous & ExtendedPictographic) != 0 ? 1 : 0;
        var conjunct = ConjunctState(0, previous);
        while (at < text.Length)
        {
            var start = at;
            var next = Properties(CodePoints.Next(text, ref at));
            if (IsBreak(previous, next, regionalIndicators, pictographic, conjunct))
            {
                return start;
            }

            var nextClass = next & ClassMask;
            regionalIndicators = nextClass == RegionalIndicator ? regionalIndicators + 1 : 0;
            pictographic =
                (next & ExtendedPictographic) != 0 ? 1
                : pictographic == 1 && nextClass == Extend ? 1
                : pictographic == 1 && nextClass == ZeroWidthJoiner ? 2
                : 0;
            conjunct = ConjunctState(conjunct, next);
            previous = next;
        }

        return text.Length;
    }

    private static bool IsBreak(int previous, int next, int regionalIndicators, int pictographic, int conjunct)
    {
        var before = previous & ClassMask;
        var after = next & ClassMask;
        if (before == CR && after == LF)
        {
            return false;
        }

        if (before is CR or LF or Control || after is CR or LF or Control)
        {
            return true;
        }

        if (
            (before == L && after is L or V or LV or LVT)
            || (before is LV or V && after is V or T)
            || (before is LVT or T && after == T)
        )
        {
            return false;
        }

        if (after is Extend or ZeroWidthJoiner || after == SpacingMark || before == Prepend)
        {
            return false;
        }

        // GB9c as of Unicode 18: a linker, any number of extenders, and then a consonant.
        if (conjunct == 2 && ((next >> ConjunctShift) & 3) == ConjunctConsonant)
        {
            return false;
        }

        // GB11: an emoji, extenders, a zero width joiner, and then an emoji.
        if (pictographic == 2 && (next & ExtendedPictographic) != 0)
        {
            return false;
        }

        // GB12 and GB13: regional indicators pair up.
        return !(before == RegionalIndicator && after == RegionalIndicator && regionalIndicators % 2 == 1);
    }

    // 2: a linker, then any number of extenders, so a following consonant joins the cluster; 0 otherwise.
    private static int ConjunctState(int state, int properties) =>
        ((properties >> ConjunctShift) & 3) switch
        {
            ConjunctLinker => 2,
            ConjunctExtend => state == 2 ? 2 : 0,
            _ => 0,
        };

    private static int Properties(int codePoint)
    {
        var index = Array.BinarySearch(GraphemeBreakTables.Starts, codePoint);
        if (index < 0)
        {
            index = ~index - 1;
        }

        return GraphemeBreakTables.Values[index];
    }
}
