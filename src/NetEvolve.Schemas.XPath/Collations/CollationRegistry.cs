namespace NetEvolve.Schemas.XPath.Collations;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations.Uca;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// Maps a collation URI to a collation (Functions and Operators 1.0, 7.3): the codepoint and the HTML ASCII case-insensitive collation are the built-in collations (and, under XPath 4.0 only, the Unicode case-insensitive collation, see <see cref="ForVersion"/>), a URI of the Unicode Collation Algorithm family resolves when the slice honors its parameters (<c>Collations/Uca</c>), a
/// relative URI is resolved against the static base URI before the lookup, and every URI that is not registered is FOCH0002 instead of a
/// silent fallback. Immutable and thread-safe: a host adds a collation through <see cref="With"/>, which returns a new registry.
/// </summary>
/// <remarks>
/// Limitations: the lookup compares the absolute URI as a string, character by character, so the registered spelling is the one that
/// matches; a collation registered under the URI of another one replaces it (later wins, as in the layers of the function registry,
/// #168); only a caller inside the assembly, or one of the packages with <c>InternalsVisibleTo</c>, can add a collation, because the
/// public API is frozen (#168, #297).
/// </remarks>
internal sealed class CollationRegistry
{
    private readonly Dictionary<string, XPathCollation> _collations;
    private readonly bool _xpath4;

    private CollationRegistry(Dictionary<string, XPathCollation> collations, bool xpath4 = false)
    {
        _collations = collations;
        _xpath4 = xpath4;
    }

    /// <summary>Gets the registry of the built-in collations: the codepoint collation and the HTML ASCII case-insensitive collation.</summary>
    public static CollationRegistry Default { get; } =
        new(
            new Dictionary<string, XPathCollation>(StringComparer.Ordinal)
            {
                [CodepointCollation.Instance.Uri] = CodepointCollation.Instance,
                [HtmlAsciiCaseInsensitiveCollation.Instance.Uri] = HtmlAsciiCaseInsensitiveCollation.Instance,
            }
        );

    /// <summary>Adds a collation under its URI.</summary>
    /// <param name="collation">The collation; one with the same URI is replaced.</param>
    /// <returns>A new registry with the collation; this registry is unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="collation"/> is <see langword="null"/>.</exception>
    public CollationRegistry With(XPathCollation collation)
    {
        ArgumentNullException.ThrowIfNull(collation);

        return new CollationRegistry(
            new Dictionary<string, XPathCollation>(_collations, StringComparer.Ordinal) { [collation.Uri] = collation },
            _xpath4
        );
    }

    /// <summary>Gets the registry that a static context of a language version sees: the Unicode case-insensitive collation is a collation of XPath 4.0, so it is known under that version only, and XPath 3.1 and lower keep raising FOCH0002 for it.</summary>
    /// <param name="version">The language version of the static context.</param>
    /// <returns>This registry, or a registry with the same collations that does, or does not, recognize the collation of XPath 4.0; the collations that a host added are kept, and one of them under the URI of a built-in collation wins.</returns>
    public CollationRegistry ForVersion(XPathVersion version)
    {
        var xpath4 = version == XPathVersion.V40;
        return xpath4 == _xpath4 ? this : new CollationRegistry(_collations, xpath4);
    }

    /// <summary>Looks a collation up.</summary>
    /// <param name="uri">The collation URI, absolute or relative.</param>
    /// <param name="staticBaseUri">The static base URI against which a relative URI is resolved, <see langword="null"/> for none.</param>
    /// <param name="collation">The collation, <see langword="null"/> when none is registered.</param>
    /// <returns><see langword="true"/> when a collation is registered for the URI; a relative URI with no absolute static base URI finds none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <see langword="null"/>.</exception>
    public bool TryResolve(string uri, StaticBase staticBaseUri, out XPathCollation? collation)
    {
        ArgumentNullException.ThrowIfNull(uri);

        var absolute = uri;
        if (!CollationUri.IsAbsolute(uri) && !CollationUri.TryResolve(uri, staticBaseUri, out absolute))
        {
            collation = null;
            return false;
        }

        if (_collations.TryGetValue(absolute, out collation))
        {
            return true;
        }

        if (_xpath4 && string.Equals(absolute, UnicodeCaseInsensitiveCollation.Instance.Uri, StringComparison.Ordinal))
        {
            collation = UnicodeCaseInsensitiveCollation.Instance;
            return true;
        }

        // The Unicode Collation Algorithm family is parametric, so it is matched by its URI pattern after the exact lookup (a registered collation of that URI wins).
        if (UcaCollationFactory.TryCreate(absolute, out var unicode))
        {
            collation = unicode;
            return true;
        }

        return false;
    }

    /// <summary>Looks a collation up and raises FOCH0002 when there is none.</summary>
    /// <param name="uri">The collation URI, absolute or relative.</param>
    /// <param name="staticBaseUri">The static base URI against which a relative URI is resolved, <see langword="null"/> for none.</param>
    /// <returns>The collation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">No collation is registered for the URI (FOCH0002).</exception>
    public XPathCollation Resolve(string uri, StaticBase staticBaseUri) =>
        TryResolve(uri, staticBaseUri, out var collation)
            ? collation!
            : throw XPathErrors.Exception(XPathErrorCodes.FOCH0002);
}
