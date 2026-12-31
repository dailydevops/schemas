namespace NetEvolve.Schemas.XPath.Collations;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>
/// The Unicode case-insensitive collation of XPath 4.0 (<c>http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive</c>,
/// Functions and Operators 4.0, 5.3.4): two strings compare as their lower-cased forms (<c>fn:lower-case</c>, with the full case mapping and
/// the Final_Sigma rule) in the codepoint collation, and the collation key of a string is its lower-cased form.
/// </summary>
/// <remarks>
/// The collation units of a string are the code points of its lower-cased form. A character that is lower-cased to more than one code point
/// (U+0130 gives U+0069 and U+0307) can be matched in part, and then the whole character counts as matched. A match never starts or ends
/// inside a surrogate pair. No culture data is used, so the result is the same on every target framework.
/// Limitation: the case mapping builds the lower-cased string, so a string whose lower-cased form is longer than the default string limit
/// of the engine is XP0006.
/// </remarks>
internal sealed class UnicodeCaseInsensitiveCollation : XPathCollation
{
    private const int CapitalSigma = 0x3A3;

    private UnicodeCaseInsensitiveCollation()
        : base("http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive") { }

    /// <summary>Gets the one instance.</summary>
    public static UnicodeCaseInsensitiveCollation Instance { get; } = new();

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public override int Compare(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        return CodepointComparison.Compare(Lower(first), Lower(second));
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public override bool AreEqual(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        return string.Equals(Lower(first), Lower(second), StringComparison.Ordinal);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public override int GetHashCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return StringComparer.Ordinal.GetHashCode(Lower(value));
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public override bool TryGetCollationKey(string value, out byte[]? key)
    {
        ArgumentNullException.ThrowIfNull(value);

        key = CodepointKey.Create(Lower(value), foldAscii: false);
        return true;
    }

    /// <inheritdoc />
    public override bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        var lowerText = Lower(text.ToString());
        var lowerValue = Lower(value.ToString());

        return lowerText.AsSpan().StartsWith(lowerValue.AsSpan(), StringComparison.Ordinal)
            && IsBoundary(lowerText, lowerValue.Length);
    }

    /// <inheritdoc />
    public override bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        var lowerText = Lower(text.ToString());
        var lowerValue = Lower(value.ToString());

        return lowerText.AsSpan().EndsWith(lowerValue.AsSpan(), StringComparison.Ordinal)
            && IsBoundary(lowerText, lowerText.Length - lowerValue.Length);
    }

    /// <inheritdoc />
    public override bool TryFind(ReadOnlySpan<char> text, ReadOnlySpan<char> value, out int index, out int length)
    {
        var lowerValue = Lower(value.ToString());
        if (lowerValue.Length == 0)
        {
            index = 0;
            length = 0;
            return true;
        }

        var source = text.ToString();
        var lowerText = Lower(source);
        var from = 0;
        while (from <= lowerText.Length - lowerValue.Length)
        {
            var found = lowerText.AsSpan(from).IndexOf(lowerValue.AsSpan(), StringComparison.Ordinal);
            if (found < 0)
            {
                break;
            }

            var at = from + found;
            if (IsBoundary(lowerText, at) && IsBoundary(lowerText, at + lowerValue.Length))
            {
                // A match that starts or ends inside the code points of one lower-cased character takes the whole character.
                MapOffsets(source, lowerText.Length, out var starts, out var ends);
                index = starts[at];
                length = ends[at + lowerValue.Length - 1] - index;
                return true;
            }

            from = at + 1;
        }

        index = -1;
        length = 0;
        return false;
    }

    /// <summary>Finds the last match of a value in a text, the lower-cased text being searched once so that the Final_Sigma context of every character is the one of the whole text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The value, not zero-length.</param>
    /// <param name="index">The index of the match in code units of <paramref name="text"/>, <c>-1</c> when there is none.</param>
    /// <param name="length">The length of the match in code units of <paramref name="text"/>.</param>
    /// <returns><see langword="true"/> when the text holds the value.</returns>
    public static bool TryFindLast(string text, string value, out int index, out int length)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(value);

        var lowerValue = Lower(value);
        var lowerText = Lower(text);
        var end = lowerText.Length;
        while (lowerValue.Length > 0 && end >= lowerValue.Length)
        {
            var at = lowerText.LastIndexOf(lowerValue, end - 1, end, StringComparison.Ordinal);
            if (at < 0)
            {
                break;
            }

            if (IsBoundary(lowerText, at) && IsBoundary(lowerText, at + lowerValue.Length))
            {
                MapOffsets(text, lowerText.Length, out var starts, out var ends);
                index = starts[at];
                length = ends[at + lowerValue.Length - 1] - index;
                return true;
            }

            end = at + lowerValue.Length - 1;
        }

        index = -1;
        length = 0;
        return false;
    }

    private static string Lower(string text) => CaseMapping.ToLower(text, XPathLimits.Default);

    // For every code unit of the lower-cased text, the start and the end of the character of the source text that it comes from.
    private static void MapOffsets(string source, int lowerLength, out int[] starts, out int[] ends)
    {
        starts = new int[lowerLength];
        ends = new int[lowerLength];
        Span<int> mapped = stackalloc int[CaseMapping.MaxExpansion];
        var span = source.AsSpan();
        var position = 0;
        var index = 0;
        while (index < span.Length)
        {
            var start = index;
            var codePoint = CodePoints.Next(span, ref index);

            // The Final_Sigma rule changes which small sigma a capital sigma gives, never how many code units.
            var units = 0;
            if (codePoint == CapitalSigma)
            {
                units = 1;
            }
            else
            {
                var count = CaseMapping.Map(codePoint, upper: false, mapped);
                for (var i = 0; i < count; i++)
                {
                    units += mapped[i] > 0xFFFF ? 2 : 1;
                }
            }

            for (var i = 0; i < units && position < lowerLength; i++)
            {
                starts[position] = start;
                ends[position] = index;
                position++;
            }
        }
    }

    // A position between two code units is a boundary of the code points unless it lies inside a surrogate pair.
    private static bool IsBoundary(string text, int position) =>
        position <= 0
        || position >= text.Length
        || !char.IsLowSurrogate(text[position])
        || !char.IsHighSurrogate(text[position - 1]);
}
