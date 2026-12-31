namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Csv;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Functions.ElementMaps;
using NetEvolve.Schemas.XPath.Functions.Html;
using NetEvolve.Schemas.XPath.Functions.Json;
using NetEvolve.Schemas.XPath.Functions.QNames;
using NetEvolve.Schemas.XPath.Functions.SchemaValidation;
using NetEvolve.Schemas.XPath.Functions.TypeAnnotations;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// Resolves a function call by expanded name and arity over three layers, the first match wins: the host functions of the static
/// context (their own layering applies, the later layer wins), the user-defined functions (the later one wins), and the frozen
/// catalog of built-in functions. A function is visible only when its version mask contains the version of the static context and
/// every host slot it needs is active. Immutable and thread-safe.
/// </summary>
/// <remarks>
/// Limitations: the registry does not reject a host or user function that shadows a built-in one in the <c>fn</c> or <c>xs</c>
/// namespace; that policy belongs to the registration (#123 AP8, #297). A host function that the host flags hide does not reveal an
/// older host layer behind it, because the static context resolves one candidate only. The compiler is not wired yet:
/// <c>LoweringContext.ResolveFunction</c> still resolves host functions only and returns <see cref="XPathHostFunction"/>, whose
/// <c>Invoke</c> skips the conversion, so its call site must switch to <see cref="TryResolve"/> and <see cref="XPathFunction.Call"/>.
/// </remarks>
internal sealed class FunctionRegistry
{
    private readonly Dictionary<XPathQName, XPathFunction[]> _builtIn;
    private readonly XPathFunction[] _user;

    private FunctionRegistry(Dictionary<XPathQName, XPathFunction[]> builtIn, XPathFunction[] user)
    {
        _builtIn = builtIn;
        _user = user;
    }

    /// <summary>Gets the built-in functions of the frozen catalog, in no defined order; host and user functions do not count.</summary>
    public IEnumerable<XPathFunction> BuiltInFunctions
    {
        get
        {
            foreach (var candidates in _builtIn.Values)
            {
                for (var i = 0; i < candidates.Length; i++)
                {
                    yield return candidates[i];
                }
            }
        }
    }

    /// <summary>Resolves a function.</summary>
    /// <param name="context">The static context: the language version and the host functions.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="activeHost">The host slots the host provides; a function that needs another slot is not found.</param>
    /// <param name="function">The function, <see langword="null"/> when there is none.</param>
    /// <returns><see langword="true"/> when a function matches the name and arity in this context.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="arity"/> is negative.</exception>
    public bool TryResolve(
        XPathStaticContext context,
        XPathQName name,
        int arity,
        XPathHostRequirements activeHost,
        out XPathFunction? function
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfLessThan(arity, 0);

        var version = context.Version.ToMask();

        if (context.TryResolveFunction(name, arity, out var host) && IsActive(host!, activeHost))
        {
            function = host as XPathFunction ?? new HostFunctionAdapter(host!);
            return true;
        }

        for (var i = _user.Length - 1; i >= 0; i--)
        {
            if (Matches(_user[i], name, arity, version, activeHost))
            {
                function = _user[i];
                return true;
            }
        }

        if (_builtIn.TryGetValue(name, out var candidates))
        {
            for (var i = 0; i < candidates.Length; i++)
            {
                if (Matches(candidates[i], name, arity, version, activeHost))
                {
                    function = BindStaticBaseUri(candidates[i], context);
                    return true;
                }
            }
        }

        // The constructor function of an atomic type that the schema provider of the static context defines (XPath 2.0, 3.10.4).
        if (arity == 1 && TryResolveUserConstructor(context, name, out var constructor))
        {
            function = constructor;
            return true;
        }

        // XPath 4.0: the same constructor function without an argument takes the context value.
        if (
            arity == 0
            && (version & XPathVersionMask.V40) != XPathVersionMask.None
            && context.Version == XPathVersion.V40
            && TryResolveUserConstructor(context, name, out var contextual)
        )
        {
            function = new ContextConstructorFunction(contextual!);
            return true;
        }

        function = null;
        return false;
    }

    private static bool TryResolveUserConstructor(
        XPathStaticContext context,
        XPathQName name,
        out ConstructorFunction? function
    )
    {
        function = null;
        var table = CastingCatalog.Default.Table;
        if (
            context.SchemaProvider is not { } provider
            || !XdmUserTypes.TryResolve(provider, name, out var id, out var type)
            || !table.IsTarget(XdmUserTypes.BuiltInAncestor(id))
        )
        {
            return false;
        }

        table = table.For(context);
        function = new ConstructorFunction(name, id, table, new UserAtomicCast(id, type!, table));
        return true;
    }

    // A call reaches the evaluation context only, so the functions that read the static base URI get the one of the static context here (#806).
    // The same holds for the collation arguments: a function that takes one gets the registry and the static base URI of the static context (#752).
    private static XPathFunction BindStaticBaseUri(XPathFunction candidate, XPathStaticContext context)
    {
        if (context.BoundFunctions.TryGetValue(candidate, out var known))
        {
            return known;
        }

        var bound = BindCore(candidate, context);
        if (!ReferenceEquals(bound, candidate))
        {
            // A new instance starts without the result and parameter types that the catalog declared for the candidate, which static typing reads.
            bound.CopyDeclarationsFrom(candidate);
        }

        return context.BoundFunctions.GetOrAdd(candidate, bound);
    }

    private static XPathFunction BindCore(XPathFunction candidate, XPathStaticContext context) =>
        // parse-QName resolves a prefix with the namespaces of the static context.
        candidate is ParseQNameFunction
            ? new ParseQNameFunction(new StaticNamespaceContext(context))
        // map-to-element resolves the prefix of a key with the namespaces of the static context.
        : candidate is MapToElementFunction ? new MapToElementFunction(new StaticNamespaceContext(context))
        : candidate is SchemaTypeAwareFunction aware && context.SchemaProvider is { } provider
            ? aware.WithSchema(provider)
        : candidate is ICollationAware
        && (
            context.StaticBase.Text is not null
            || !ReferenceEquals(context.Collations, CollationRegistry.Default)
            || !ReferenceEquals(context.DefaultCollation, CodepointCollation.Instance)
        )
            ? candidate.WithCollations(
                new CollationScope(context.Collations, context.StaticBase, context.DefaultCollation)
            )
        : context.StaticBase.Text is null ? candidate
        : candidate switch
        {
            StaticBaseUriFunction => new StaticBaseUriFunction(context.StaticBase),
            ResolveUriFunction resolve => new ResolveUriFunction(context.StaticBase, resolve.IsVersion40),
            ParseXmlFunction parse => new ParseXmlFunction(
                parse.TakesOptions,
                context.StaticBase,
                null,
                parse.IsVersion40
            ),
            ParseXmlFragmentFunction fragment => new ParseXmlFragmentFunction(
                fragment.TakesOptions,
                context.StaticBase,
                null,
                fragment.IsVersion40
            ),
            TransformFunction transform => new TransformFunction(context.StaticBase, transform.IsVersion40),
            DocFunction doc => new DocFunction(doc.TakesOptions, doc.IsVersion40, context.StaticBase),
            XsdValidatorFunction => new XsdValidatorFunction(context.StaticBase),
            DocAvailableFunction available => new DocAvailableFunction(
                available.TakesOptions,
                available.IsVersion40,
                context.StaticBase
            ),
            CollectionFunction collection => new CollectionFunction(collection.TakesOptions, context.StaticBase),
            UriCollectionFunction uris => new UriCollectionFunction(uris.TakesOptions, context.StaticBase),
            Xslt20UnparsedTextFunction => new Xslt20UnparsedTextFunction(context.StaticBase),
            Xslt20UnparsedTextAvailableFunction => new Xslt20UnparsedTextAvailableFunction(context.StaticBase),
            UnparsedTextFunction text => new UnparsedTextFunction(text.TakesOptions, context.StaticBase),
            UnparsedTextAvailableFunction available => new UnparsedTextAvailableFunction(
                available.TakesOptions,
                context.StaticBase
            ),
            UnparsedTextLinesFunction lines => new UnparsedTextLinesFunction(lines.TakesOptions, context.StaticBase),
            JsonToXmlFunction json => new JsonToXmlFunction(json.TakesOptions, json.IsVersion40, context.StaticBase),
            CsvDocFunction => new CsvDocFunction(context.StaticBase),
            HtmlDocFunction => new HtmlDocFunction(context.StaticBase),
            JsonDocFunction json => new JsonDocFunction(json.TakesOptions, context.StaticBase, json.IsVersion40),
            UnparsedBinaryFunction => new UnparsedBinaryFunction(context.StaticBase),
            _ => candidate,
        };

    /// <summary>Answers <c>function-available</c>: whether <see cref="TryResolve"/> finds the function.</summary>
    /// <param name="context">The static context.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="activeHost">The host slots the host provides.</param>
    /// <returns><see langword="true"/> when a function matches.</returns>
    /// <remarks>Limitation: this overload needs the arity; <see cref="IsAvailable(XPathStaticContext, XPathQName, XPathHostRequirements)"/> answers the one-argument form (#587).</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="arity"/> is negative.</exception>
    public bool IsAvailable(XPathStaticContext context, XPathQName name, int arity, XPathHostRequirements activeHost) =>
        TryResolve(context, name, arity, activeHost, out _);

    /// <summary>Answers the one-argument form of <c>function-available</c>: whether a function of the name is found for some arity.</summary>
    /// <param name="context">The static context.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="activeHost">The host slots the host provides.</param>
    /// <returns><see langword="true"/> when <see cref="TryResolve"/> finds a function of the name for at least one arity.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public bool IsAvailable(XPathStaticContext context, XPathQName name, XPathHostRequirements activeHost)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The host function that wins can change only where a candidate starts or ends, so the minimum arity and the one after the maximum cover every case.
        var hosts = context.HostFunctionsNamed(name);
        for (var i = 0; i < hosts.Count; i++)
        {
            if (
                ResolvesActive(context, name, hosts[i].MinArity, activeHost)
                || (
                    hosts[i].MaxArity < int.MaxValue && ResolvesActive(context, name, hosts[i].MaxArity + 1, activeHost)
                )
            )
            {
                return true;
            }
        }

        var version = context.Version.ToMask();
        for (var i = 0; i < _user.Length; i++)
        {
            if (MatchesAnyArity(_user[i], name, version, activeHost))
            {
                return true;
            }
        }

        if (_builtIn.TryGetValue(name, out var candidates))
        {
            for (var i = 0; i < candidates.Length; i++)
            {
                if (MatchesAnyArity(candidates[i], name, version, activeHost))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ResolvesActive(
        XPathStaticContext context,
        XPathQName name,
        int arity,
        XPathHostRequirements activeHost
    ) => context.TryResolveFunction(name, arity, out var host) && IsActive(host!, activeHost);

    private static bool MatchesAnyArity(
        XPathFunction function,
        XPathQName name,
        XPathVersionMask version,
        XPathHostRequirements activeHost
    ) =>
        function.Name == name
        && (function.Versions & version) != XPathVersionMask.None
        && IsActive(function, activeHost);

    /// <summary>Asks whether the catalog of built-in functions defines a name and arity under a language version; host and user functions do not count.</summary>
    /// <param name="version">The language version.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <returns><see langword="true"/> when a built-in function matches; the host slots a function needs do not matter.</returns>
    /// <remarks>The query behind a static-context option that accepts host functions in the default function namespace only for names the catalog does not define (#150, P-X2); the option itself is not part of this registry.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version, or <paramref name="arity"/> is negative.</exception>
    public bool IsDefinedByCatalog(XPathVersion version, XPathQName name, int arity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XPathVersion.V20);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XPathVersion.V40);
        ArgumentOutOfRangeException.ThrowIfLessThan(arity, 0);

        if (!_builtIn.TryGetValue(name, out var candidates))
        {
            return false;
        }

        var mask = version.ToMask();
        for (var i = 0; i < candidates.Length; i++)
        {
            if (
                arity >= candidates[i].MinArity
                && arity <= candidates[i].MaxArity
                && (candidates[i].Versions & mask) != XPathVersionMask.None
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Creates a registry with a further layer of user-defined functions on top of this one.</summary>
    /// <param name="functions">The functions; the later entry wins, and the list is copied.</param>
    /// <returns>The new registry; this one does not change.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="functions"/> or one of its entries is <see langword="null"/>.</exception>
    public FunctionRegistry WithUserFunctions(IReadOnlyList<XPathFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);

        var user = new XPathFunction[_user.Length + functions.Count];
        Array.Copy(_user, user, _user.Length);
        for (var i = 0; i < functions.Count; i++)
        {
            ArgumentNullException.ThrowIfNull(functions[i]);

            user[_user.Length + i] = functions[i];
        }

        return new FunctionRegistry(_builtIn, user);
    }

    /// <summary>Creates the registry of the built-in functions.</summary>
    /// <param name="functions">The functions.</param>
    /// <returns>The registry.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="functions"/> or one of its entries is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Two functions register the same expanded name for an overlapping arity and version.</exception>
    internal static FunctionRegistry Create(IReadOnlyList<XPathFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);

        var byName = new Dictionary<XPathQName, List<XPathFunction>>();
        for (var i = 0; i < functions.Count; i++)
        {
            var function = functions[i];
            ArgumentNullException.ThrowIfNull(function);

            if (!byName.TryGetValue(function.Name, out var same))
            {
                same = [];
                byName.Add(function.Name, same);
            }

            for (var j = 0; j < same.Count; j++)
            {
                if (Overlaps(same[j], function))
                {
                    throw new InvalidOperationException(
                        $"The function {function.Name} is registered twice for an overlapping arity and version."
                    );
                }
            }

            same.Add(function);
        }

        var builtIn = new Dictionary<XPathQName, XPathFunction[]>(byName.Count);
        foreach (var entry in byName)
        {
            builtIn.Add(entry.Key, entry.Value.ToArray());
        }

        return new FunctionRegistry(builtIn, []);
    }

    private static bool Overlaps(XPathFunction a, XPathFunction b) =>
        a.MinArity <= b.MaxArity
        && b.MinArity <= a.MaxArity
        && (a.Versions & b.Versions) != XPathVersionMask.None
        && !AreDistinctXsltHosts(a.HostRequirements, b.HostRequirements);

    // The XSLT 2.0 and XSLT 3.0 rule sets of one function (format-number) differ only by these two flags and may share a version mask.
    private static bool AreDistinctXsltHosts(XPathHostRequirements a, XPathHostRequirements b) =>
        a != b
        && (a == XPathHostRequirements.Xslt20Host || a == XPathHostRequirements.Xslt30Host)
        && (b == XPathHostRequirements.Xslt20Host || b == XPathHostRequirements.Xslt30Host);

    private static bool Matches(
        XPathFunction function,
        XPathQName name,
        int arity,
        XPathVersionMask version,
        XPathHostRequirements activeHost
    ) =>
        function.Name == name
        && arity >= function.MinArity
        && arity <= function.MaxArity
        && (function.Versions & version) != XPathVersionMask.None
        && IsActive(function, activeHost);

    private static bool IsActive(XPathHostFunction function, XPathHostRequirements activeHost) =>
        (function.HostRequirements & ~activeHost) == XPathHostRequirements.None;
}
