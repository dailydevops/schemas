namespace NetEvolve.Schemas.XPath.Context;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;

/// <summary>The static context of an expression (XPath 2.0, 2.1.1): immutable and thread-safe.</summary>
/// <remarks>
/// Host functions form layers, in the order they were added through <see cref="Builder.WithLibrary"/> or
/// <see cref="Builder.WithFunction"/>. When two layers define the same expanded name and a matching arity, the later layer
/// wins; inside one library the later entry wins. A function whose <see cref="XPathHostFunction.Versions"/> exclude the
/// <see cref="Version"/> of the context is not visible.
/// </remarks>
public sealed class XPathStaticContext
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";
    private const string SchemaInstanceNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const string LocalFunctionNamespace = "http://www.w3.org/2005/xquery-local-functions";
    private const int DefaultMaxRecursionDepth = 100;

    private readonly Dictionary<string, string> _namespaces;
    private readonly Dictionary<XPathQName, string?> _variables;
    private readonly Dictionary<XPathQName, int> _hostSlots;
    private readonly XPathFunctionLibrary[] _layers;
    private readonly CollationRegistry _collations;
    private readonly CollationRegistry _versionCollations;
    private readonly ConcurrentDictionary<XPathFunction, XPathFunction> _boundFunctions = new();
    private readonly string? _defaultCollationSource;

    private XPathStaticContext(Builder builder)
    {
        Version = builder.Version;
        XPath10Compatibility = builder.Compatibility;
        BaseUri = builder.BaseUri;
        StaticBase = builder.StaticBase;
        DefaultElementNamespace = builder.DefaultElementNamespace;
        AnyElementNamespace = builder.AnyElementNamespace;
        UndeclaredNodeTypeNames = builder.UndeclaredNodeTypeNames;
        DefaultFunctionNamespace = builder.DefaultFunctionNamespace;
        FunctionResolver = builder.FunctionResolver;
        MaxRecursionDepth = builder.MaxRecursionDepth ?? DefaultMaxRecursionDepth;
        HasRecursionDepth = builder.MaxRecursionDepth is not null;
        _namespaces = new Dictionary<string, string>(builder.Namespaces, StringComparer.Ordinal);
        _variables = new Dictionary<XPathQName, string?>(builder.Variables);
        _hostSlots = new Dictionary<XPathQName, int>(builder.HostSlots);
        _layers = [.. builder.Layers];
        _collations = builder.Collations;
        _versionCollations = builder.Collations.ForVersion(builder.Version);
        _defaultCollationSource = builder.DefaultCollationSource;
        SchemaProvider = builder.SchemaProvider;
        NamedItemTypes = builder.NamedItemTypes;
        LabeledRecordTypes = builder.LabeledRecordTypes;
        StaticTyping = builder.StaticTyping;
        UnboundedTemporal = builder.UnboundedTemporal;
        ErrorPositions = builder.ErrorPositions;

        // Resolved here, so the order of WithDefaultCollation, WithCollation, and WithBaseUri does not matter; an unknown URI is FOCH0002.
        DefaultCollation = _defaultCollationSource is null
            ? CodepointCollation.Instance
            : _versionCollations.Resolve(_defaultCollationSource, StaticBase);
    }

    /// <summary>Gets the default static context: XPath 2.0, no compatibility mode, no host function.</summary>
    public static XPathStaticContext Default { get; } = new Builder().Build();

    /// <summary>Gets the language version.</summary>
    public XPathVersion Version { get; }

    /// <summary>Gets the provider of the schema definitions that are in scope; <see langword="null"/> when only the built-in types are.</summary>
    public IXPathSchemaProvider? SchemaProvider { get; }

    /// <summary>Gets the named item types that are in scope, which a host language declares; <see langword="null"/> when there are none.</summary>
    internal IXPathNamedItemTypes? NamedItemTypes { get; }

    /// <summary>Gets the module that the lowering records errors against, which a host language of the level that reports positions sets; <see langword="null"/> records none.</summary>
    internal ErrorPositionSource? ErrorPositions { get; }

    /// <summary>Gets the labeled record types that are in scope, which a host language declares; <see langword="null"/> when there are none.</summary>
    internal IXPathLabeledRecordTypes? LabeledRecordTypes { get; }

    /// <summary>
    /// Gets a value indicating whether casts, comparisons, arithmetic, and functions of date, time, Gregorian, and duration values keep years
    /// and month counts of more than 17 digits (<see cref="Xml.Datatypes.DateTime.XsdBigDateTime"/>, <see cref="Xml.Datatypes.Duration.XsdBigDuration"/>). Off by default.
    /// </summary>
    /// <remarks>
    /// Limitations: <see cref="Xdm.Values.XdmItem.TryGetDateTime"/> and <see cref="Xdm.Values.XdmItem.TryGetDuration"/> return
    /// <see langword="false"/> for such a value; read it with <see cref="Xdm.Values.XdmItem.TryGetBigDateTime"/> and
    /// <see cref="Xdm.Values.XdmItem.TryGetBigDuration"/>. Beyond the cap, the formatting functions fall back to the Gregorian calendar
    /// for every other calendar and ignore the place argument.
    /// </remarks>
    public bool UnboundedTemporal { get; }

    /// <summary>Gets a value indicating whether the optional XPath 2.0 Static Typing Feature is on; the default is <see langword="false"/>.</summary>
    /// <remarks>
    /// Static typing is optional and off by default: with the option off, expressions are typed dynamically and only the basic static
    /// checks run. The option is accepted for XPath 2.0 and 3.x contexts and rejected by <see cref="Builder.Build"/> together with
    /// XPath 1.0 compatibility mode. With the option on, an argument that cannot match the static signature of a function, a map key
    /// that is empty, and a lookup or dynamic call on an operand that cannot be a map, array, or function fail with XPTY0004 at compile
    /// time; an expression whose type is not known precisely is accepted. The static type of the context item is <c>item()</c>: the
    /// static context declares no focus type, so a host that guarantees a node as the context item can narrow it only once such a
    /// declaration exists, which would be an additive change.
    /// </remarks>
    public bool StaticTyping { get; }

    /// <summary>Gets a value indicating whether XPath 1.0 compatibility mode is on.</summary>
    public bool XPath10Compatibility { get; }

    /// <summary>Gets the base URI, <see langword="null"/> when there is none.</summary>
    /// <remarks>
    /// A base given as text that <see cref="Uri"/> cannot hold on this runtime (on some, one beyond its length limit) gives
    /// <see langword="null"/> here; the expressions still resolve against it.
    /// </remarks>
    public Uri? BaseUri { get; }

    internal StaticBase StaticBase { get; }

    /// <summary>Gets the default element namespace, <see langword="null"/> for none.</summary>
    public string? DefaultElementNamespace { get; }

    /// <summary>
    /// Gets a value indicating whether an unprefixed element name matches an element in any namespace, or in none, and an unprefixed type name is in the
    /// XML Schema namespace (the value <c>##any</c> of the XSLT 4.0 attribute <c>xpath-default-namespace</c>). Host code of this assembly family sets it.
    /// </summary>
    internal bool AnyElementNamespace { get; }

    // XQuery only: an unknown type name in element(N, T) or attribute(N, T) is XPST0008 instead of XPST0051, and, in XQuery 3.0 and 3.1, a cast target that is no simple type in scope is XQST0052 and xs:anySimpleType is XPST0080.
    internal bool UndeclaredNodeTypeNames { get; }

    /// <summary>Gets the deepest nesting the compiler accepts; the parser rejects a deeper expression with XPST0003, and, when it was set, the lowering and the evaluation recurse under the same bound.</summary>
    /// <remarks>The default is 100, the bound of the parser; until it is set, the lowering and the evaluation keep their own default depth.</remarks>
    public int MaxRecursionDepth { get; }

    internal bool HasRecursionDepth { get; }

    /// <summary>Gets the default function namespace: the function namespace unless <see cref="Builder.WithDefaultFunctionNamespace"/> set another one.</summary>
    public string DefaultFunctionNamespace { get; }

    /// <summary>Gets the resolver of the functions that are neither built in nor host functions; <see langword="null"/> for none.</summary>
    internal IXPathFunctionResolver? FunctionResolver { get; }

    internal CollationRegistry Collations => _versionCollations;

    /// <summary>Gets the functions that were bound to this context, by the catalog function they come from, so that every call site of one function gets the same instance (function items of two references to one function are then recognized as equivalent).</summary>
    internal ConcurrentDictionary<XPathFunction, XPathFunction> BoundFunctions => _boundFunctions;

    /// <summary>Gets the default collation (XPath 2.0, 2.1.1): the codepoint collation unless <see cref="Builder.WithDefaultCollation"/> set another one.</summary>
    internal XPathCollation DefaultCollation { get; }

    /// <summary>Gets the absolute URI of the default collation, which <c>fn:default-collation</c> returns.</summary>
#pragma warning disable CA1056 // The collation URI is a string of the specification.
    public string DefaultCollationUri => DefaultCollation.Uri;
#pragma warning restore CA1056

    /// <summary>Looks a collation up by its URI.</summary>
    /// <param name="uri">The collation URI; a relative URI is resolved against <see cref="BaseUri"/>.</param>
    /// <param name="collation">The collation, <see langword="null"/> when none is registered.</param>
    /// <returns><see langword="true"/> when a collation is registered for the URI; the codepoint collation always is.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <see langword="null"/>.</exception>
#pragma warning disable CA1054 // The collation URI is a string of the specification, which may be relative.
    public bool TryGetCollation(string uri, out XPathCollation? collation) =>
        _versionCollations.TryResolve(uri, StaticBase, out collation);
#pragma warning restore CA1054

    /// <summary>Creates a builder that starts from this context.</summary>
    /// <returns>The builder.</returns>
    public Builder ToBuilder() => new(this);

    // XPath 4.0 declares the prefix err (2.1.1); a binding of the caller replaces it, and lower versions do not have it.
    internal bool TryResolveNamespace(string prefix, out string? namespaceUri)
    {
        if (_namespaces.TryGetValue(prefix, out namespaceUri))
        {
            return true;
        }

        if (Version == XPathVersion.V40 && string.Equals(prefix, "err", StringComparison.Ordinal))
        {
            namespaceUri = XPathErrorCode.StandardNamespace;
            return true;
        }

        return false;
    }

    internal bool TryGetVariableType(XPathQName name, out string? declaredType) =>
        _variables.TryGetValue(name, out declaredType);

    // The slot of a variable that the host keeps in the slot array of the evaluation context (see XPathVariables.AttachSlots).
    internal bool TryGetHostSlot(XPathQName name, out int slot) => _hostSlots.TryGetValue(name, out slot);

    /// <summary>Asks whether a host function of an expanded name is visible under the language version of this context, whatever its arity.</summary>
    /// <param name="name">The expanded name.</param>
    /// <returns><see langword="true"/> when a host function of that name, in any layer, is visible under <see cref="Version"/>.</returns>
    /// <remarks>The any-arity probe behind the one-argument form of <c>fn:function-available</c> (#587). It ignores the host slots a function needs.</remarks>
    public bool HasFunction(XPathQName name) => HostFunctionsNamed(name).Count > 0;

    internal List<XPathHostFunction> HostFunctionsNamed(XPathQName name)
    {
        var version = Version.ToMask();
        var found = new List<XPathHostFunction>();
        for (var layer = 0; layer < _layers.Length; layer++)
        {
            var functions = _layers[layer].Functions;
            for (var i = 0; i < functions.Count; i++)
            {
                if (functions[i].Name == name && (functions[i].Versions & version) != XPathVersionMask.None)
                {
                    found.Add(functions[i]);
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Gets the namespace of an unprefixed function name for a call with an arity. Under XPath 4.0 a function in no namespace that
    /// the host registered with that name and arity comes first, while the default function namespace is the initial one; otherwise the name is in <see cref="DefaultFunctionNamespace"/>
    /// (XSLT 4.0 draft, "Function Name and Arity").
    /// </summary>
    /// <param name="localName">The local name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <returns>The empty string for a no-namespace function of the host, otherwise the default function namespace.</returns>
    internal string UnprefixedFunctionNamespace(string localName, int arity) =>
        Version == XPathVersion.V40
        && HasInitialDefaultFunctionNamespace
        && TryResolveFunction(new XPathQName(string.Empty, localName), arity, out _)
            ? string.Empty
            : DefaultFunctionNamespace;

    /// <summary>
    /// Gets a value indicating whether the default function namespace is the function namespace, its initial value. Under XPath 4.0 only then
    /// does a function in no namespace take precedence over a function of the default function namespace; a declared default function namespace
    /// is the only namespace of an unprefixed name.
    /// </summary>
    internal bool HasInitialDefaultFunctionNamespace =>
        string.Equals(DefaultFunctionNamespace, FunctionNamespace, StringComparison.Ordinal);

    internal bool TryResolveFunction(XPathQName name, int arity, out XPathHostFunction? function)
    {
        var version = Version.ToMask();
        for (var layer = _layers.Length - 1; layer >= 0; layer--)
        {
            var functions = _layers[layer].Functions;
            for (var i = functions.Count - 1; i >= 0; i--)
            {
                var candidate = functions[i];
                if (
                    candidate.Name == name
                    && arity >= candidate.MinArity
                    && arity <= candidate.MaxArity
                    && (candidate.Versions & version) != XPathVersionMask.None
                )
                {
                    function = candidate;
                    return true;
                }
            }
        }

        // A host language resolves its own functions last, and never one that the built-in catalog defines (XQuery 1.0, 2.2.3).
        if (
            FunctionResolver is { } resolver
            && !FunctionCatalog.Default.Registry.IsDefinedByCatalog(Version, name, arity)
            && resolver.TryResolve(name, arity, out var resolved)
            && resolved is not null
            && arity >= resolved.MinArity
            && arity <= resolved.MaxArity
            && (resolved.Versions & version) != XPathVersionMask.None
        )
        {
            function = resolved;
            return true;
        }

        function = null;
        return false;
    }

    /// <summary>Builds a static context. Not thread-safe.</summary>
    public sealed class Builder
    {
        internal Builder()
        {
            // The prefixes that XPath 2.0, 2.1.1, pre-declares in the statically known namespaces; a binding of the caller replaces them.
            Namespaces = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["xml"] = XmlNamespace,
                ["xs"] = SchemaNamespace,
                ["xsi"] = SchemaInstanceNamespace,
                ["fn"] = FunctionNamespace,
                ["local"] = LocalFunctionNamespace,
            };
            Variables = [];
            HostSlots = [];
            Layers = [];
            Collations = CollationRegistry.Default;
            DefaultFunctionNamespace = FunctionNamespace;
        }

        internal Builder(XPathStaticContext source)
        {
            Version = source.Version;
            Compatibility = source.XPath10Compatibility;
            BaseUri = source.BaseUri;
            StaticBase = source.StaticBase;
            DefaultElementNamespace = source.DefaultElementNamespace;
            AnyElementNamespace = source.AnyElementNamespace;
            UndeclaredNodeTypeNames = source.UndeclaredNodeTypeNames;
            DefaultFunctionNamespace = source.DefaultFunctionNamespace;
            FunctionResolver = source.FunctionResolver;
            MaxRecursionDepth = source.HasRecursionDepth ? source.MaxRecursionDepth : null;
            Namespaces = new Dictionary<string, string>(source._namespaces, StringComparer.Ordinal);
            Variables = new Dictionary<XPathQName, string?>(source._variables);
            HostSlots = new Dictionary<XPathQName, int>(source._hostSlots);
            Layers = [.. source._layers];
            Collations = source._collations;
            DefaultCollationSource = source._defaultCollationSource;
            SchemaProvider = source.SchemaProvider;
            NamedItemTypes = source.NamedItemTypes;
            LabeledRecordTypes = source.LabeledRecordTypes;
            StaticTyping = source.StaticTyping;
            UnboundedTemporal = source.UnboundedTemporal;
            ErrorPositions = source.ErrorPositions;
        }

        internal XPathVersion Version { get; private set; }

        internal bool Compatibility { get; private set; }

        internal Uri? BaseUri { get; private set; }

        internal StaticBase StaticBase { get; private set; }

        internal string? DefaultElementNamespace { get; private set; }

        internal bool AnyElementNamespace { get; private set; }

        internal bool UndeclaredNodeTypeNames { get; private set; }

        internal string DefaultFunctionNamespace { get; private set; }

        internal IXPathFunctionResolver? FunctionResolver { get; private set; }

        internal int? MaxRecursionDepth { get; private set; }

        internal Dictionary<string, string> Namespaces { get; }

        internal Dictionary<XPathQName, string?> Variables { get; }

        internal Dictionary<XPathQName, int> HostSlots { get; }

        internal List<XPathFunctionLibrary> Layers { get; }

        internal CollationRegistry Collations { get; private set; }

        internal string? DefaultCollationSource { get; private set; }

        internal IXPathSchemaProvider? SchemaProvider { get; private set; }

        internal IXPathNamedItemTypes? NamedItemTypes { get; private set; }

        internal IXPathLabeledRecordTypes? LabeledRecordTypes { get; private set; }

        internal bool StaticTyping { get; private set; }

        /// <summary>Sets the language version.</summary>
        /// <param name="version">The version.</param>
        /// <returns>This builder.</returns>
        public Builder WithVersion(XPathVersion version)
        {
            Version = version;
            return this;
        }

        /// <summary>Turns XPath 1.0 compatibility mode on or off.</summary>
        /// <param name="enabled">Whether the mode is on.</param>
        /// <returns>This builder.</returns>
        public Builder WithXPath10Compatibility(bool enabled)
        {
            Compatibility = enabled;
            return this;
        }

        internal bool UnboundedTemporal { get; private set; }

        internal ErrorPositionSource? ErrorPositions { get; private set; }

        /// <summary>Sets the module that the lowering records errors against.</summary>
        /// <param name="source">The module, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        internal Builder WithErrorPositions(ErrorPositionSource? source)
        {
            ErrorPositions = source;
            return this;
        }

        /// <summary>Opts casts, comparisons, arithmetic, and functions into the unbounded temporal types, see <see cref="XPathStaticContext.UnboundedTemporal"/>.</summary>
        /// <param name="enabled">Whether values beyond 17 digits are kept.</param>
        /// <returns>This builder.</returns>
        public Builder WithUnboundedTemporal(bool enabled)
        {
            UnboundedTemporal = enabled;
            return this;
        }

        /// <summary>Sets the base URI.</summary>
        /// <param name="uri">The base URI, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        public Builder WithBaseUri(Uri? uri)
        {
            BaseUri = uri;
            StaticBase = uri;
            return this;
        }

        /// <summary>Sets the base URI from its text, which <see cref="Uri"/> and its length limit do not restrict.</summary>
        /// <param name="uri">The base URI, <see langword="null"/> for none; one without a scheme counts as none for the expressions.</param>
        /// <returns>This builder.</returns>
        /// <remarks>A literal <see langword="null"/> argument binds to <see cref="WithBaseUri(Uri?)"/>.</remarks>
        [OverloadResolutionPriority(-1)]
        public Builder WithBaseUri(string? uri)
        {
            BaseUri = XmlDocumentTree.ViewOf(uri);
            StaticBase = StaticBase.Of(uri);
            return this;
        }

        /// <summary>Sets the deepest nesting the compiler accepts, for the parser and, with it, the lowering and the evaluation.</summary>
        /// <param name="depth">The depth, from one to the recursion depth ceiling of 200, the depth that is safe on a 1 MB stack; the default is 100.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="depth"/> is below one or above the ceiling.</exception>
        public Builder WithMaxRecursionDepth(int depth)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(depth, Limits.XPathLimits.MaxRecursionDepthCeiling);

            MaxRecursionDepth = depth;
            return this;
        }

        /// <summary>Binds a prefix to a namespace name; a later binding replaces an earlier one.</summary>
        /// <param name="prefix">The prefix.</param>
        /// <param name="namespaceName">The namespace name.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
        /// <exception cref="System.ArgumentException"><paramref name="prefix"/> is empty.</exception>
        public Builder WithNamespace(string prefix, string namespaceName)
        {
            ArgumentNullException.ThrowIfNullOrEmpty(prefix);
            ArgumentNullException.ThrowIfNull(namespaceName);

            Namespaces[prefix] = namespaceName;
            return this;
        }

        /// <summary>Sets the default element namespace.</summary>
        /// <param name="namespaceName">The namespace name, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        public Builder WithDefaultElementNamespace(string? namespaceName)
        {
            DefaultElementNamespace = namespaceName;
            AnyElementNamespace = false;
            return this;
        }

        /// <summary>Makes an unprefixed element name match in any namespace and an unprefixed type name belong to the XML Schema namespace; a later default element namespace replaces it.</summary>
        /// <returns>This builder.</returns>
        internal Builder WithAnyElementNamespace()
        {
            DefaultElementNamespace = null;
            AnyElementNamespace = true;
            return this;
        }

        /// <summary>Raises XPST0008, as XQuery does, for an unknown type name in an element or attribute test.</summary>
        /// <returns>This builder.</returns>
        internal Builder WithUndeclaredNodeTypeNames()
        {
            UndeclaredNodeTypeNames = true;
            return this;
        }

        /// <summary>Sets the default function namespace, the namespace of an unprefixed function name (XQuery 1.0, 4.12 and the prolog setter <c>declare default function namespace</c>).</summary>
        /// <param name="namespaceName">The namespace name; the function namespace by default.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="namespaceName"/> is <see langword="null"/>.</exception>
        internal Builder WithDefaultFunctionNamespace(string namespaceName)
        {
            ArgumentNullException.ThrowIfNull(namespaceName);

            DefaultFunctionNamespace = namespaceName;
            return this;
        }

        // The host functions of the libraries and of the function resolver, both removed.
        internal Builder WithoutHostFunctions()
        {
            Layers.Clear();
            FunctionResolver = null;
            return this;
        }

        /// <summary>Sets the resolver of the functions that are neither built in nor host functions of this context; a host language resolves its user-defined functions here.</summary>
        /// <param name="resolver">The resolver, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        internal Builder WithFunctionResolver(IXPathFunctionResolver? resolver)
        {
            FunctionResolver = resolver;
            return this;
        }

        /// <summary>Declares a variable.</summary>
        /// <param name="name">The variable name.</param>
        /// <param name="declaredType">The declared sequence type, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        public Builder WithVariable(XPathQName name, string? declaredType = null)
        {
            Variables[name] = declaredType;
            _ = HostSlots.Remove(name);
            return this;
        }

        /// <summary>Declares a variable whose value the host keeps in a slot of the evaluation context; a later declaration of the name wins.</summary>
        /// <param name="name">The variable name.</param>
        /// <param name="hostSlot">The index into the slot array attached with <see cref="XPathVariables.AttachSlots"/>.</param>
        /// <param name="declaredType">The declared sequence type, <see langword="null"/> for none; a host language declares prolog and external variables with it.</param>
        /// <returns>This builder.</returns>
        internal Builder WithVariable(XPathQName name, int hostSlot, string? declaredType = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(hostSlot);

            Variables[name] = declaredType;
            HostSlots[name] = hostSlot;
            return this;
        }

        /// <summary>Adds a host function as a layer of its own.</summary>
        /// <param name="function">The function.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="function"/> is <see langword="null"/>.</exception>
        public Builder WithFunction(XPathHostFunction function)
        {
            ArgumentNullException.ThrowIfNull(function);

            return WithLibrary(new XPathFunctionLibrary(function.Name.LocalName, [function]));
        }

        /// <summary>Adds a host library as the topmost layer.</summary>
        /// <param name="library">The library.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="library"/> is <see langword="null"/>.</exception>
        public Builder WithLibrary(XPathFunctionLibrary library)
        {
            ArgumentNullException.ThrowIfNull(library);

            Layers.Add(library);
            return this;
        }

        /// <summary>Adds a host collation under its URI; a collation with the same URI that was added before, or a built-in one, is replaced.</summary>
        /// <param name="collation">The collation.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="collation"/> is <see langword="null"/>.</exception>
        public Builder WithCollation(XPathCollation collation)
        {
            ArgumentNullException.ThrowIfNull(collation);

            Collations = Collations.With(collation);
            return this;
        }

        /// <summary>Sets the default collation: the collation of a function that takes a collation argument and gets none, of the string comparison operators, and of <c>fn:default-collation</c>.</summary>
        /// <param name="uri">The collation URI; a relative URI is resolved against the base URI at <see cref="Build"/>, so the order of the calls does not matter.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="uri"/> is <see langword="null"/>.</exception>
        /// <exception cref="System.ArgumentException"><paramref name="uri"/> is empty.</exception>
        /// <remarks>An unknown collation is reported by <see cref="Build"/> as FOCH0002.</remarks>
#pragma warning disable CA1054 // The collation URI is a string of the specification, which may be relative.
        public Builder WithDefaultCollation(string uri)
#pragma warning restore CA1054
        {
            ArgumentNullException.ThrowIfNullOrEmpty(uri);

            DefaultCollationSource = uri;
            return this;
        }

        /// <summary>Registers the provider of the schema definitions that are in scope (schema-aware processing, DEF-40); registration is API-only, the query prolog has no <c>import schema</c>.</summary>
        /// <param name="provider">The provider, <see langword="null"/> to keep the built-in types only.</param>
        /// <returns>This builder.</returns>
        public Builder WithSchemaProvider(IXPathSchemaProvider? provider)
        {
            SchemaProvider = provider;
            return this;
        }

        /// <summary>Registers the named item types that are in scope (a host language declares them).</summary>
        /// <param name="types">The table, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        internal Builder WithNamedItemTypes(IXPathNamedItemTypes? types)
        {
            NamedItemTypes = types;
            return this;
        }

        /// <summary>Registers the labeled record types that are in scope (a host language declares them).</summary>
        /// <param name="types">The table, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        internal Builder WithLabeledRecordTypes(IXPathLabeledRecordTypes? types)
        {
            LabeledRecordTypes = types;
            return this;
        }

        /// <summary>Turns the optional XPath 2.0 Static Typing Feature on or off.</summary>
        /// <param name="enabled">Whether the feature is on; the default of a context is off.</param>
        /// <returns>This builder.</returns>
        /// <remarks>The option is part of the context and survives <see cref="XPathStaticContext.ToBuilder"/>. <see cref="Build"/> rejects it together with XPath 1.0 compatibility mode.</remarks>
        public Builder WithStaticTyping(bool enabled = true)
        {
            StaticTyping = enabled;
            return this;
        }

        /// <summary>Builds an immutable static context; later changes to this builder do not affect it.</summary>
        /// <returns>The context.</returns>
        /// <exception cref="Errors.XPathException">The default collation is not registered (FOCH0002).</exception>
        /// <exception cref="InvalidOperationException">Static typing and XPath 1.0 compatibility mode are both on; the feature does not exist in XPath 1.0.</exception>
        public XPathStaticContext Build()
        {
            if (StaticTyping && Compatibility)
            {
                throw new InvalidOperationException(
                    "Static typing cannot be combined with XPath 1.0 compatibility mode."
                );
            }

            return new(this);
        }
    }
}
