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
/// unknown be ignored, never a known parameter with an unsupported value. The strengths primary, secondary, tertiary (the default of
/// the specification), and quaternary (the same as tertiary unless <c>alternate=shifted</c>) are supported, with
/// <c>caseLevel</c>, <c>caseFirst</c>, <c>alternate</c>, <c>maxVariable</c>, <c>numeric</c>, <c>backwards</c>, and <c>reorder</c> for a few scripts; <c>identical</c> compares the canonical decomposition as a last level. The collations are cached by URI, up to <see cref="CacheLimit"/>, so a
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

        if (
            !TryParse(
                uri,
                out var strength,
                out var caseLevel,
                out var caseFirst,
                out var normalization,
                out var options
            )
        )
        {
            collation = null;
            return false;
        }

        collation = new UcaCollation(uri, DucetTable.Shared, strength, caseLevel, caseFirst, normalization, options);
        if (Cache.Count < CacheLimit)
        {
            collation = Cache.GetOrAdd(uri, collation);
        }

        return true;
    }

    /// <summary>Empties the cache, so a test that depends on its content does not depend on the tests that ran before.</summary>
    internal static void ClearCache() => Cache.Clear();

    private static bool TryParse(
        string uri,
        out UcaStrength strength,
        out bool caseLevel,
        out UcaCaseFirst caseFirst,
        out bool normalization,
        out UcaOptions options
    )
    {
        options = default;
        normalization = false;
        strength = UcaStrength.Tertiary;
        caseLevel = false;
        caseFirst = UcaCaseFirst.Off;
        if (!uri.StartsWith(BaseUri, StringComparison.Ordinal))
        {
            return false;
        }

        // The URI without parameters is the collation with all defaults (tertiary strength).
        if (uri.Length == BaseUri.Length)
        {
            return true;
        }

        if (uri[BaseUri.Length] != '?')
        {
            return false;
        }

        var rest = uri.AsSpan(BaseUri.Length + 1);
        var seen = ParameterSet.None;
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
            if (
                !TryParameter(
                    name,
                    value,
                    ref seen,
                    ref strength,
                    ref caseLevel,
                    ref caseFirst,
                    ref normalization,
                    ref options,
                    ref fallbackNo,
                    ref unknown
                )
            )
            {
                return false;
            }
        }

        return !(fallbackNo && unknown);
    }

    // Returns false for a value this slice does not honor, a repeated parameter, or a malformed one.
    private static bool TryParameter(
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> value,
        ref ParameterSet seen,
        ref UcaStrength strength,
        ref bool caseLevel,
        ref UcaCaseFirst caseFirst,
        ref bool normalization,
        ref UcaOptions options,
        ref bool fallbackNo,
        ref bool unknown
    )
    {
        if (Is(name, "strength"))
        {
            var known = true;
            if (Is(value, "primary") || Is(value, "1"))
            {
                strength = UcaStrength.Primary;
            }
            else if (Is(value, "secondary") || Is(value, "2"))
            {
                strength = UcaStrength.Secondary;
            }
            else if (Is(value, "tertiary") || Is(value, "3"))
            {
                strength = UcaStrength.Tertiary;
            }
            else if (Is(value, "quaternary") || Is(value, "4"))
            {
                strength = UcaStrength.Quaternary;
            }
            else if (Is(value, "identical") || Is(value, "5"))
            {
                strength = UcaStrength.Identical;
            }
            else
            {
                known = false;
            }

            return Mark(ref seen, ParameterSet.Strength) && known;
        }

        if (Is(name, "fallback"))
        {
            fallbackNo = Is(value, "no");
            return Mark(ref seen, ParameterSet.Fallback) && (fallbackNo || Is(value, "yes"));
        }

        if (Is(name, "caseFirst"))
        {
            var known = true;
            if (Is(value, "upper"))
            {
                caseFirst = UcaCaseFirst.Upper;
            }
            else if (Is(value, "lower"))
            {
                caseFirst = UcaCaseFirst.Lower;
            }
            else
            {
                known = Is(value, "off");
            }

            return Mark(ref seen, ParameterSet.CaseFirst) && known;
        }

        if (Is(name, "alternate"))
        {
            var known = true;
            if (Is(value, "shifted"))
            {
                options = options with { Alternate = UcaAlternate.Shifted };
            }
            else if (Is(value, "blanked"))
            {
                options = options with { Alternate = UcaAlternate.Blanked };
            }
            else
            {
                known = Is(value, "non-ignorable");
            }

            return Mark(ref seen, ParameterSet.Alternate) && known;
        }

        if (Is(name, "normalization"))
        {
            normalization = Is(value, "yes");
            return Mark(ref seen, ParameterSet.Normalization) && (normalization || Is(value, "no"));
        }

        if (Is(name, "caseLevel"))
        {
            caseLevel = Is(value, "yes");
            return Mark(ref seen, ParameterSet.CaseLevel) && (caseLevel || Is(value, "no"));
        }

        if (Is(name, "numeric"))
        {
            options = options with { Numeric = Is(value, "yes") };
            return Mark(ref seen, ParameterSet.Numeric) && (options.Numeric || Is(value, "no"));
        }

        if (Is(name, "backwards"))
        {
            options = options with { Backwards = Is(value, "yes") };
            return Mark(ref seen, ParameterSet.Backwards) && (options.Backwards || Is(value, "no"));
        }

        if (Is(name, "maxVariable"))
        {
            var known = true;
            if (Is(value, "space"))
            {
                options = options with { MaxVariable = UcaMaxVariable.Space };
            }
            else if (Is(value, "symbol"))
            {
                options = options with { MaxVariable = UcaMaxVariable.Symbol };
            }
            else if (Is(value, "currency"))
            {
                options = options with { MaxVariable = UcaMaxVariable.Currency };
            }
            else
            {
                known = Is(value, "punct");
            }

            return Mark(ref seen, ParameterSet.MaxVariable) && known;
        }

        if (Is(name, "reorder"))
        {
            var known = UcaReorder.TryParse(value, out var reorder);
            options = options with { Reorder = reorder };
            return Mark(ref seen, ParameterSet.Reorder) && known;
        }

        if (Is(name, "lang") || Is(name, "version"))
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
        Reorder = 512,
    }
}
