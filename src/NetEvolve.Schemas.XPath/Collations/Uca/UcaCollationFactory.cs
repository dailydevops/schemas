namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;
using System.Collections.Concurrent;

/// <summary>
/// Creates the collation of a URI of the Unicode Collation Algorithm family: <c>http://www.w3.org/2013/collation/UCA</c>, optionally followed
/// by <c>?</c> and parameters <c>name=value</c> separated by semicolons (Functions and Operators 3.1, 5.3.3).
/// </summary>
/// <remarks>
/// A URI resolves only when this slice honors every parameter exactly; otherwise the lookup finds nothing and the registry raises FOCH0002.
/// There is no silent fallback to other behavior: <c>fallback=yes</c>, the default of the specification, only lets a parameter whose name is
/// unknown be ignored, never a known parameter with an unsupported value. The default strength of the specification is tertiary, so a URI
/// without <c>strength=primary</c> (or <c>1</c>) is refused for now. The collations are cached by URI, up to <see cref="CacheLimit"/>, so a
/// URI in a hot expression is parsed once and a flood of distinct URIs cannot grow the cache.
/// </remarks>
internal static class UcaCollationFactory
{
    /// <summary>The number of collations the cache keeps.</summary>
    internal const int CacheLimit = 64;

    private const string BaseUri = "http://www.w3.org/2013/collation/UCA";

    private static readonly ConcurrentDictionary<string, UcaCollation> Cache = new(StringComparer.Ordinal);

    /// <summary>Creates the collation of a URI.</summary>
    /// <param name="uri">The absolute collation URI.</param>
    /// <param name="collation">The collation, <see langword="null"/> when the URI is not one this slice honors.</param>
    /// <returns><see langword="true"/> when the URI names a supported collation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <see langword="null"/>.</exception>
    public static bool TryCreate(string uri, out UcaCollation? collation)
    {
        ArgumentNullException.ThrowIfNull(uri);

        if (Cache.TryGetValue(uri, out collation))
        {
            return true;
        }

        if (!IsSupported(uri))
        {
            collation = null;
            return false;
        }

        collation = new UcaCollation(uri, DucetTable.Shared);
        if (Cache.Count < CacheLimit)
        {
            collation = Cache.GetOrAdd(uri, collation);
        }

        return true;
    }

    /// <summary>Empties the cache, so a test that depends on its content does not depend on the tests that ran before.</summary>
    internal static void ClearCache() => Cache.Clear();

    private static bool IsSupported(string uri)
    {
        if (
            !uri.StartsWith(BaseUri, StringComparison.Ordinal)
            || uri.Length == BaseUri.Length
            || uri[BaseUri.Length] != '?'
        )
        {
            return false;
        }

        var rest = uri.AsSpan(BaseUri.Length + 1);
        var seen = ParameterSet.None;
        var primary = false;
        var fallbackNo = false;
        var unknown = false;
        while (!rest.IsEmpty)
        {
            var end = rest.IndexOf(';');
            var segment = end < 0 ? rest : rest.Slice(0, end);
            rest = end < 0 ? default : rest.Slice(end + 1);
            if (segment.IsEmpty)
            {
                continue;
            }

            var equals = segment.IndexOf('=');
            if (equals <= 0)
            {
                return false;
            }

            var name = segment.Slice(0, equals);
            var value = segment.Slice(equals + 1);
            if (!TryParameter(name, value, ref seen, ref primary, ref fallbackNo, ref unknown))
            {
                return false;
            }
        }

        return primary && !(fallbackNo && unknown);
    }

    // Returns false for a value this slice does not honor, a repeated parameter, or a malformed one.
    private static bool TryParameter(
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> value,
        ref ParameterSet seen,
        ref bool primary,
        ref bool fallbackNo,
        ref bool unknown
    )
    {
        if (Is(name, "strength"))
        {
            primary = Is(value, "primary") || Is(value, "1");
            return Mark(ref seen, ParameterSet.Strength) && primary;
        }

        if (Is(name, "fallback"))
        {
            fallbackNo = Is(value, "no");
            return Mark(ref seen, ParameterSet.Fallback) && (fallbackNo || Is(value, "yes"));
        }

        if (Is(name, "caseFirst"))
        {
            return Mark(ref seen, ParameterSet.CaseFirst)
                && (Is(value, "upper") || Is(value, "lower") || Is(value, "off"));
        }

        if (Is(name, "alternate"))
        {
            return Mark(ref seen, ParameterSet.Alternate) && Is(value, "non-ignorable");
        }

        if (Is(name, "normalization"))
        {
            return Mark(ref seen, ParameterSet.Normalization) && Is(value, "no");
        }

        if (Is(name, "caseLevel"))
        {
            return Mark(ref seen, ParameterSet.CaseLevel) && Is(value, "no");
        }

        if (Is(name, "numeric"))
        {
            return Mark(ref seen, ParameterSet.Numeric) && Is(value, "no");
        }

        if (Is(name, "backwards"))
        {
            return Mark(ref seen, ParameterSet.Backwards) && Is(value, "no");
        }

        if (Is(name, "maxVariable"))
        {
            return Mark(ref seen, ParameterSet.MaxVariable)
                && (Is(value, "space") || Is(value, "punct") || Is(value, "symbol") || Is(value, "currency"));
        }

        if (Is(name, "lang") || Is(name, "reorder") || Is(name, "version"))
        {
            return false;
        }

        unknown = true;
        return true;
    }

    private static bool Mark(ref ParameterSet seen, ParameterSet parameter)
    {
        var repeated = (seen & parameter) != 0;
        seen |= parameter;
        return !repeated;
    }

    private static bool Is(ReadOnlySpan<char> text, string literal) => text.SequenceEqual(literal.AsSpan());

    [Flags]
    private enum ParameterSet
    {
        None = 0,
        Strength = 1,
        Fallback = 2,
        CaseFirst = 4,
        Alternate = 8,
        Normalization = 16,
        CaseLevel = 32,
        Numeric = 64,
        Backwards = 128,
        MaxVariable = 256,
    }
}
