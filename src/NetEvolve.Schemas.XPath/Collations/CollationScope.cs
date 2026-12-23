namespace NetEvolve.Schemas.XPath.Collations;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The collations a call can name: the registry of the static context and the static base URI against which a relative collation URI is
/// resolved (Functions and Operators 1.0, 7.3). The function registry binds a collation-aware built-in function to one when it resolves
/// the function (next to the static base URI of <c>fn:static-base-uri</c>); a call that was not bound sees <see cref="Default"/>. Immutable and thread-safe.
/// </summary>
/// <remarks>A call without a collation argument uses the default collation of the static context (the codepoint collation unless the host set another one, #1576).</remarks>
internal sealed class CollationScope
{
    private readonly CollationRegistry _registry;
    private readonly StaticBase _staticBaseUri;
    private readonly XPathCollation _default;

    /// <summary>Initializes a new instance of the <see cref="CollationScope"/> class.</summary>
    /// <param name="registry">The collations a collation argument can name.</param>
    /// <param name="staticBaseUri">The static base URI against which a relative collation URI is resolved, <see langword="null"/> for none.</param>
    /// <param name="defaultCollation">The default collation, <see langword="null"/> for the codepoint collation.</param>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> is <see langword="null"/>.</exception>
    public CollationScope(CollationRegistry registry, StaticBase staticBaseUri, XPathCollation? defaultCollation = null)
    {
        ArgumentNullException.ThrowIfNull(registry);

        _registry = registry;
        _staticBaseUri = staticBaseUri;
        _default = defaultCollation ?? CodepointCollation.Instance;
    }

    /// <summary>Gets the scope of the built-in collations and no static base URI.</summary>
    public static CollationScope Default { get; } = new(CollationRegistry.Default, null);

    /// <summary>Gets the default collation: the one of a call without a collation argument, and the answer of <c>fn:default-collation</c>.</summary>
    public XPathCollation DefaultCollation => _default;

    /// <summary>Asks whether a collation URI is recognized, the question that <c>fn:collation-available</c> answers.</summary>
    /// <param name="uri">The collation URI, absolute or relative.</param>
    /// <returns><see langword="true"/> when the same lookup that raises FOCH0002 finds a collation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <see langword="null"/>.</exception>
    public bool IsAvailable(string uri) => _registry.TryResolve(uri, _staticBaseUri, out _);

    /// <summary>Resolves the collation argument of a call.</summary>
    /// <param name="arguments">The converted arguments of the call.</param>
    /// <param name="index">The position of the collation argument; a call with fewer arguments, or an empty argument, uses the default collation.</param>
    /// <returns>The collation.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
    /// <exception cref="Errors.XPathException">The collation is not registered (FOCH0002).</exception>
    public XPathCollation Resolve(ReadOnlySpan<XdmSequence> arguments, int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 0);

        if (index >= arguments.Length || arguments[index].IsEmpty)
        {
            return _default;
        }

        _ = arguments[index][0].TryGetString(out var uri);
        return _registry.Resolve(uri!, _staticBaseUri);
    }
}
