namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A collation of the Unicode Collation Algorithm family (<c>http://www.w3.org/2013/collation/UCA</c>, Functions and Operators 3.1, 5.3.3) at
/// primary, secondary, tertiary, quaternary, or identical strength, optionally with a case level and <c>caseFirst</c>, over the DUCET: the strings are compared by their sequences of primary weights, then, when those
/// are equal and the strength allows, by their secondary and by their tertiary weights, so case counts from tertiary and accents from
/// secondary strength. Code points without an entry get their implicit weights, so the order is total.
/// </summary>
/// <remarks>
/// Limitations of this slice: normalization is applied only with <c>normalization=yes</c> (otherwise a precomposed letter has its own entry; a decomposed sequence of a base
/// letter and a combining mark of a contraction is not combined), and the Han ideographs share the weights of the unassigned range. The substring operations (<see cref="UcaSearch"/>),
/// <c>normalization=yes</c>, and <c>backwards=yes</c> allocate.
/// </remarks>
internal sealed class UcaCollation : XPathCollation
{
    private readonly DucetTable _table;
    private readonly UcaStrength _strength;
    private readonly UcaLevel[] _levels;
    private readonly bool _normalization;
    private readonly UcaOptions _options;

    /// <summary>Initializes a new instance of the <see cref="UcaCollation"/> class.</summary>
    /// <param name="uri">The absolute URI that names the collation, with its parameters.</param>
    /// <param name="table">The table.</param>
    /// <param name="strength">The highest level that is compared; primary when omitted.</param>
    /// <param name="caseLevel">Whether a case-only level is compared after the secondary level (primary strength: after the primary level).</param>
    /// <param name="caseFirst">Which case sorts first: at the case level with <paramref name="caseLevel"/>, otherwise at the tertiary level.</param>
    /// <param name="normalization">Whether the strings are put in canonical decomposition before the collation elements are read (<c>normalization=yes</c>).</param>
    /// <param name="options">How variable elements, digits, and the secondary weights count.</param>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> or <paramref name="table"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="strength"/> is not a defined strength.</exception>
    public UcaCollation(
        string uri,
        DucetTable table,
        UcaStrength strength = UcaStrength.Primary,
        bool caseLevel = false,
        UcaCaseFirst caseFirst = UcaCaseFirst.Off,
        bool normalization = false,
        UcaOptions options = default
    )
        : base(uri)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentOutOfRangeException.ThrowIfLessThan((int)strength, (int)UcaStrength.Primary);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)strength, (int)UcaStrength.Identical);
        ArgumentOutOfRangeException.ThrowIfLessThan((int)caseFirst, (int)UcaCaseFirst.Off);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)caseFirst, (int)UcaCaseFirst.Lower);

        _table = table;
        _strength = strength;
        _normalization = normalization;
        _options = options;
        _levels = Levels(strength, caseLevel, caseFirst, options.Alternate == UcaAlternate.Shifted);
    }

    // The levels in the order they are compared. The quaternary level has weights only with alternate=shifted.
    private static UcaLevel[] Levels(UcaStrength strength, bool caseLevel, UcaCaseFirst caseFirst, bool shifted)
    {
        var upperFirst = caseFirst == UcaCaseFirst.Upper;
        var levels = new List<UcaLevel> { UcaLevel.Primary };
        if (strength >= UcaStrength.Secondary)
        {
            levels.Add(UcaLevel.Secondary);
        }

        if (caseLevel)
        {
            levels.Add(upperFirst ? UcaLevel.CaseUpperFirst : UcaLevel.Case);
        }

        if (strength >= UcaStrength.Tertiary)
        {
            levels.Add(
                caseLevel ? UcaLevel.TertiaryWithoutCase
                : upperFirst ? UcaLevel.TertiaryUpperFirst
                : UcaLevel.Tertiary
            );
        }

        if (shifted && strength >= UcaStrength.Quaternary)
        {
            levels.Add(UcaLevel.Quaternary);
        }

        return [.. levels];
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public override int Compare(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        if (_normalization)
        {
            first = CanonicalDecomposition.Decompose(first);
            second = CanonicalDecomposition.Decompose(second);
        }

        foreach (var level in _levels)
        {
            var result =
                _options.Backwards && level == UcaLevel.Secondary
                    ? CompareBackwards(first, second, level)
                    : CompareLevel(first, second, level);
            if (result != 0)
            {
                return result;
            }
        }

        return _strength == UcaStrength.Identical ? CompareCodePoints(first, second) : 0;
    }

    // The identical level (UTS #10, 8.1): the code points of the canonical decomposition, in code point order (not UTF-16 order).
    private static int CompareCodePoints(string first, string second)
    {
        var left = CanonicalDecomposition.Decompose(first);
        var right = CanonicalDecomposition.Decompose(second);
        var i = 0;
        var j = 0;
        while (i < left.Length && j < right.Length)
        {
            var a = CanonicalDecomposition.ReadCodePoint(left, ref i);
            var b = CanonicalDecomposition.ReadCodePoint(right, ref j);
            if (a != b)
            {
                return a < b ? -1 : 1;
            }
        }

        return i < left.Length ? 1 : (j < right.Length ? -1 : 0);
    }

    private int CompareLevel(string first, string second, UcaLevel level)
    {
        var left = new UcaLevelReader(first.AsSpan(), _table, level, _options);
        var right = new UcaLevelReader(second.AsSpan(), _table, level, _options);
        while (true)
        {
            var hasLeft = left.TryNext(out var a);
            var hasRight = right.TryNext(out var b);
            if (!hasLeft || !hasRight)
            {
                return hasLeft ? 1 : (hasRight ? -1 : 0);
            }

            if (a != b)
            {
                return a < b ? -1 : 1;
            }
        }
    }

    // backwards=yes: the weights of the level compare from the last to the first; this allocates the two weight lists.
    private int CompareBackwards(string first, string second, UcaLevel level)
    {
        var left = Weights(first, level);
        var right = Weights(second, level);
        var i = left.Count - 1;
        var j = right.Count - 1;
        for (; i >= 0 && j >= 0; i--, j--)
        {
            if (left[i] != right[j])
            {
                return left[i] < right[j] ? -1 : 1;
            }
        }

        return i >= 0 ? 1 : (j >= 0 ? -1 : 0);
    }

    private List<int> Weights(string value, UcaLevel level)
    {
        var weights = new List<int>(value.Length);
        var reader = new UcaLevelReader(value.AsSpan(), _table, level, _options);
        while (reader.TryNext(out var weight))
        {
            weights.Add(weight);
        }

        return weights;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public override int GetHashCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (_normalization)
        {
            value = CanonicalDecomposition.Decompose(value);
        }

        var hash = 17;
        foreach (var level in _levels)
        {
            var reader = new UcaLevelReader(value.AsSpan(), _table, level, _options);
            while (reader.TryNext(out var weight))
            {
                hash = unchecked((hash * 31) + weight);
            }

            // A separator, so that a weight of one level cannot continue into the next.
            hash = unchecked(hash * 31);
        }

        if (_strength == UcaStrength.Identical)
        {
            var decomposed = CanonicalDecomposition.Decompose(value);
            var index = 0;
            while (index < decomposed.Length)
            {
                hash = unchecked((hash * 31) + CanonicalDecomposition.ReadCodePoint(decomposed, ref index));
            }
        }

        return hash;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The key is the weights of every compared level in level order, each weight as four octets (most significant first), and four zero
    /// octets after each level (a weight is never zero, so a shorter level sorts first); at identical strength the code points of the
    /// canonical decomposition follow, four octets each. Compared octet by octet, the keys follow <see cref="Compare"/>, and equal strings
    /// give equal keys.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public override bool TryGetCollationKey(string value, out byte[]? key)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (_normalization)
        {
            value = CanonicalDecomposition.Decompose(value);
        }

        var octets = new List<byte>(value.Length * 12);
        foreach (var level in _levels)
        {
            if (_options.Backwards && level == UcaLevel.Secondary)
            {
                var weights = Weights(value, level);
                for (var i = weights.Count - 1; i >= 0; i--)
                {
                    AppendOctets(octets, weights[i]);
                }
            }
            else
            {
                var reader = new UcaLevelReader(value.AsSpan(), _table, level, _options);
                while (reader.TryNext(out var weight))
                {
                    AppendOctets(octets, weight);
                }
            }

            AppendOctets(octets, 0);
        }

        if (_strength == UcaStrength.Identical)
        {
            var decomposed = CanonicalDecomposition.Decompose(value);
            var index = 0;
            while (index < decomposed.Length)
            {
                AppendOctets(octets, CanonicalDecomposition.ReadCodePoint(decomposed, ref index));
            }
        }

        key = octets.ToArray();
        return true;
    }

    private static void AppendOctets(List<byte> octets, int value)
    {
        octets.Add((byte)(value >> 24));
        octets.Add((byte)(value >> 16));
        octets.Add((byte)(value >> 8));
        octets.Add((byte)value);
    }

    /// <inheritdoc />
    public override bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        var wanted = Search(value);
        return wanted.IsIgnorable || Search(text).StartsWith(wanted);
    }

    /// <inheritdoc />
    public override bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        var wanted = Search(value);
        return wanted.IsIgnorable || Search(text).EndsWith(wanted);
    }

    /// <inheritdoc />
    public override bool TryFind(ReadOnlySpan<char> text, ReadOnlySpan<char> value, out int index, out int length)
    {
        var wanted = Search(value);
        if (wanted.IsIgnorable)
        {
            index = 0;
            length = 0;
            return true;
        }

        return Search(text).TryFind(wanted, out index, out length);
    }

    private UcaSearch Search(ReadOnlySpan<char> value) =>
        UcaSearch.Create(
            value.ToString(),
            _table,
            _levels,
            _options,
            _normalization,
            _strength == UcaStrength.Identical
        );
}
