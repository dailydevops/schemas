#pragma warning disable CA1054, CA1056 // Collation URIs are strings of the specification (a relative one resolves against the static base URI), not System.Uri.
namespace NetEvolve.Schemas.XPath.Api;

using System;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// A collation (Functions and Operators 1.0, 7.3): the rules to compare strings and to find a string in another one. A host adds its own
/// through <see cref="XPathStaticContext.Builder.WithCollation"/>.
/// </summary>
/// <remarks>
/// Implementations are stateless or thread-safe, and compare without allocating where they can. <see cref="Compare"/> and
/// <see cref="AreEqual"/> take strings, which every caller has at hand, so that the codepoint collation reuses
/// <c>CodepointComparison</c>; the matching operations take spans, because the callers cut the result from the text.
/// </remarks>
public abstract class XPathCollation
{
    /// <summary>Initializes a new instance of the <see cref="XPathCollation"/> class.</summary>
    /// <param name="uri">The absolute URI that names the collation.</param>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uri"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="uri"/> has no scheme, so it is not absolute.</exception>
    protected XPathCollation(string uri)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(uri);
        ArgumentOutOfRangeException.ThrowIfEqual(CollationUri.IsAbsolute(uri), false);

        Uri = uri;
    }

    /// <summary>Gets the absolute URI that names the collation.</summary>
    public string Uri { get; }

    /// <summary>Compares two strings.</summary>
    /// <param name="first">The first string.</param>
    /// <param name="second">The second string.</param>
    /// <returns>Less than zero when the first string precedes the second, zero when they are equal, greater than zero otherwise; the magnitude carries no meaning.</returns>
    public abstract int Compare(string first, string second);

    /// <summary>Tests two strings for equality in this collation.</summary>
    /// <param name="first">The first string.</param>
    /// <param name="second">The second string.</param>
    /// <returns><see langword="true"/> when the strings are equal.</returns>
    public virtual bool AreEqual(string first, string second) => Compare(first, second) == 0;

    /// <summary>Tests whether a text starts with a value.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the text starts with the value; always for a zero-length value.</returns>
    public abstract bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value);

    /// <summary>Tests whether a text ends with a value.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the text ends with the value; always for a zero-length value.</returns>
    public abstract bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value);

    /// <summary>Finds the first match of a value in a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The value.</param>
    /// <param name="index">The index of the match in code units, <c>-1</c> when there is none.</param>
    /// <param name="length">The length of the match in code units; it may differ from the length of the value in a collation that matches strings of different lengths.</param>
    /// <returns><see langword="true"/> when the text holds the value.</returns>
    public abstract bool TryFind(ReadOnlySpan<char> text, ReadOnlySpan<char> value, out int index, out int length);

    /// <summary>Gets a hash code of a string that is the same for every string that <see cref="AreEqual"/> finds equal to it; <c>fn:distinct-values</c> hashes through it.</summary>
    /// <param name="value">The string.</param>
    /// <returns>The hash code. The default is a constant, which is correct for any equality but makes <c>fn:distinct-values</c> quadratic for strings; override it with a hash of the sort key to get the linear set.</returns>
    public virtual int GetHashCode(string value) => 0;

    /// <summary>Gets the collation key of a string (Functions and Operators 3.1, 5.3.3): the octets that <c>fn:collation-key</c> returns as an <c>xs:base64Binary</c> value.</summary>
    /// <param name="value">The string.</param>
    /// <param name="key">The key, <see langword="null"/> when the collation gives none. Two strings that <see cref="AreEqual"/> finds equal have keys with the same octets, and two strings that it finds different have different keys; compared octet by octet, the keys follow <see cref="Compare"/> where the collation can.</param>
    /// <returns><see langword="true"/> when the collation gives a key. The default is <see langword="false"/>, which makes <c>fn:collation-key</c> raise FOCH0004 (the collation does not support collation units), so a collation written before keys existed stays valid; override it to opt in. The caller owns the returned array.</returns>
    public virtual bool TryGetCollationKey(string value, out byte[]? key)
    {
        key = null;
        return false;
    }
}
