namespace NetEvolve.Schemas.XPath.Collations;

using System;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The HTML ASCII case-insensitive collation (<c>http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive</c>,
/// Functions and Operators 3.1, 5.3.2): the letters A to Z fold to a to z, every other character compares by code point.
/// </summary>
/// <remarks>
/// Limitation: only the 26 ASCII letters fold, so <c>é</c> and <c>É</c> differ. A match never starts or ends inside a surrogate pair,
/// as in the codepoint collation. No culture data is used, and nothing here allocates.
/// </remarks>
internal sealed class HtmlAsciiCaseInsensitiveCollation : XPathCollation
{
    private HtmlAsciiCaseInsensitiveCollation()
        : base("http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive") { }

    /// <summary>Gets the one instance.</summary>
    public static HtmlAsciiCaseInsensitiveCollation Instance { get; } = new();

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public override int Compare(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        var length = first.Length < second.Length ? first.Length : second.Length;
        for (var i = 0; i < length; i++)
        {
            var a = first[i];
            var b = second[i];
            if (a != b && Lower(a) != Lower(b))
            {
                return Order(Lower(a)) - Order(Lower(b));
            }
        }

        return first.Length - second.Length;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public override bool AreEqual(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        return first.Length == second.Length && Matches(first.AsSpan(), second.AsSpan());
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public override int GetHashCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var hash = 17;
        foreach (var unit in value)
        {
            hash = unchecked((hash * 31) + Lower(unit));
        }

        return hash;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public override bool TryGetCollationKey(string value, out byte[]? key)
    {
        key = CodepointKey.Create(value, foldAscii: true);
        return true;
    }

    /// <inheritdoc />
    public override bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        value.Length <= text.Length && Matches(text.Slice(0, value.Length), value) && IsBoundary(text, value.Length);

    /// <inheritdoc />
    public override bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        value.Length <= text.Length
        && Matches(text.Slice(text.Length - value.Length), value)
        && IsBoundary(text, text.Length - value.Length);

    /// <inheritdoc />
    public override bool TryFind(ReadOnlySpan<char> text, ReadOnlySpan<char> value, out int index, out int length)
    {
        length = value.Length;
        for (var from = 0; from <= text.Length - value.Length; from++)
        {
            if (
                Matches(text.Slice(from, value.Length), value)
                && IsBoundary(text, from)
                && IsBoundary(text, from + value.Length)
            )
            {
                index = from;
                return true;
            }
        }

        index = -1;
        return false;
    }

    // Both spans have the same length.
    private static bool Matches(ReadOnlySpan<char> first, ReadOnlySpan<char> second)
    {
        for (var i = 0; i < first.Length; i++)
        {
            if (first[i] != second[i] && Lower(first[i]) != Lower(second[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static char Lower(char unit) => unit is >= 'A' and <= 'Z' ? (char)(unit | 0x20) : unit;

    // The code units D800 to DFFF are the surrogates of the supplementary code points, which follow U+E000 to U+FFFF.
    private static int Order(char unit) =>
        unit < 0xD800 ? unit
        : unit >= 0xE000 ? unit - 0x800
        : unit + 0x2000;

    private static bool IsBoundary(ReadOnlySpan<char> text, int position) =>
        position <= 0
        || position >= text.Length
        || !char.IsLowSurrogate(text[position])
        || !char.IsHighSurrogate(text[position - 1]);
}
