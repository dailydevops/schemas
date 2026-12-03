namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// A collation of the Unicode Collation Algorithm family (<c>http://www.w3.org/2013/collation/UCA</c>, Functions and Operators 3.1, 5.3.3) at
/// primary strength over the DUCET: two strings are equal when their sequences of primary weights are equal, so case and accents do not
/// count. Code points without an entry get their implicit weights, so the order is total.
/// </summary>
/// <remarks>
/// Limitations of this slice: only the primary level is compared (the URI factory refuses every other strength), the variable
/// elements are non-ignorable, no normalization is applied (a precomposed letter has its own entry; a decomposed sequence of a base
/// letter and a combining mark of a contraction is not combined), the Han ideographs share the weights of the unassigned range, and the
/// substring operations need collation units and raise FOCH0004. Nothing here allocates.
/// </remarks>
internal sealed class UcaCollation : XPathCollation
{
    private readonly DucetTable _table;

    /// <summary>Initializes a new instance of the <see cref="UcaCollation"/> class.</summary>
    /// <param name="uri">The absolute URI that names the collation, with its parameters.</param>
    /// <param name="table">The table.</param>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> or <paramref name="table"/> is <see langword="null"/>.</exception>
    public UcaCollation(string uri, DucetTable table)
        : base(uri)
    {
        ArgumentNullException.ThrowIfNull(table);

        _table = table;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public override int Compare(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        var left = new UcaPrimaryReader(first.AsSpan(), _table);
        var right = new UcaPrimaryReader(second.AsSpan(), _table);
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

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public override int GetHashCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var reader = new UcaPrimaryReader(value.AsSpan(), _table);
        var hash = 17;
        while (reader.TryNext(out var primary))
        {
            hash = unchecked((hash * 31) + primary);
        }

        return hash;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">Always: the collation does not support collation units yet (FOCH0004).</exception>
    public override bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        throw XPathErrors.Exception(XPathErrorCodes.FOCH0004);

    /// <inheritdoc />
    /// <exception cref="XPathException">Always: the collation does not support collation units yet (FOCH0004).</exception>
    public override bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        throw XPathErrors.Exception(XPathErrorCodes.FOCH0004);

    /// <inheritdoc />
    /// <exception cref="XPathException">Always: the collation does not support collation units yet (FOCH0004).</exception>
    public override bool TryFind(ReadOnlySpan<char> text, ReadOnlySpan<char> value, out int index, out int length) =>
        throw XPathErrors.Exception(XPathErrorCodes.FOCH0004);
}
