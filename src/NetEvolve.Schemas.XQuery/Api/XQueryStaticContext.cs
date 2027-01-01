namespace NetEvolve.Schemas.XQuery.Api;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>The static context of a query: immutable and thread-safe.</summary>
public sealed class XQueryStaticContext
{
    private const int DefaultMaxModuleCount = 16;

    private XQueryStaticContext(
        XPathStaticContext inner,
        XQueryVersion version,
        IXQueryModuleResolver? moduleResolver,
        int maxModuleCount,
        IXQuerySchemaResolver? schemaResolver = null,
        IXPathDocumentValidator? schemaTypeValidator = null
    )
    {
        SchemaResolver = schemaResolver;
        SchemaTypeValidator = schemaTypeValidator;
        Inner = inner;
        Version = version;
        ModuleResolver = moduleResolver;
        MaxModuleCount = maxModuleCount;
    }

    /// <summary>Gets the default static context: XQuery 1.0, no host function, every module import denied.</summary>
    public static XQueryStaticContext Default { get; } =
        new(XPathStaticContext.Default, XQueryVersion.V10, null, DefaultMaxModuleCount);

    internal XPathStaticContext Inner { get; }

    /// <summary>Gets the language version.</summary>
    public XQueryVersion Version { get; }

    /// <summary>Gets the base URI, <see langword="null"/> when there is none.</summary>
    public Uri? BaseUri => Inner.BaseUri;

    /// <summary>Gets the default element namespace, <see langword="null"/> for none.</summary>
    public string? DefaultElementNamespace => Inner.DefaultElementNamespace;

    /// <summary>Gets the deepest nesting of the query text.</summary>
    public int MaxRecursionDepth => Inner.MaxRecursionDepth;

    /// <summary>Gets the most library modules one compilation loads.</summary>
    public int MaxModuleCount { get; }

    /// <summary>Gets the resolver of <c>import module</c>; <see langword="null"/> denies every import.</summary>
    public IXQueryModuleResolver? ModuleResolver { get; }

    /// <summary>Gets the resolver of <c>import schema</c>; <see langword="null"/>, the default, keeps schema awareness off, so that <c>import schema</c> is <c>XQST0009</c> and <c>validate</c> is <c>XQST0075</c>.</summary>
    public IXQuerySchemaResolver? SchemaResolver { get; }

    /// <summary>Gets the validator that compiles the imported schema documents while the query is compiled, so that sequence types and the context item type can use their types; <see langword="null"/>, the default, keeps them out of those types.</summary>
    public IXPathDocumentValidator? SchemaTypeValidator { get; }

    /// <summary>Creates a builder that starts from this context.</summary>
    /// <returns>The builder.</returns>
    public Builder ToBuilder() => new(this);

    /// <summary>Builds a static context. Not thread-safe.</summary>
    public sealed class Builder
    {
        private readonly XPathStaticContext.Builder _inner;
        private XQueryVersion _version;
        private IXQueryModuleResolver? _moduleResolver;
        private int _maxModuleCount;
        private IXQuerySchemaResolver? _schemaResolver;
        private IXPathDocumentValidator? _schemaTypeValidator;

        internal Builder(XQueryStaticContext source)
        {
            _inner = source.Inner.ToBuilder();
            _version = source.Version;
            _moduleResolver = source.ModuleResolver;
            _maxModuleCount = source.MaxModuleCount;
            _schemaResolver = source.SchemaResolver;
            _schemaTypeValidator = source.SchemaTypeValidator;
        }

        /// <summary>Sets the language version. <see cref="XQueryVersion.V40"/> selects a draft specification (QT4 Community Group draft, <c>qt4cg/qtspecs</c> commit <c>f0c99407</c>) that may still change.</summary>
        /// <param name="version">The version.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
        public Builder WithVersion(XQueryVersion version)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)version, (uint)XQueryVersion.V40);

            _version = version;
            return this;
        }

        /// <summary>Sets the base URI.</summary>
        /// <param name="uri">The base URI, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        public Builder WithBaseUri(Uri? uri)
        {
            _ = _inner.WithBaseUri(uri);
            return this;
        }

        /// <summary>Sets the base URI from its text.</summary>
        /// <param name="uri">The base URI, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        [OverloadResolutionPriority(-1)]
        public Builder WithBaseUri(string? uri)
        {
#pragma warning disable CA2234 // The string overload has no length limit.
            _ = _inner.WithBaseUri(uri);
#pragma warning restore CA2234
            return this;
        }

        /// <summary>Binds a prefix to a namespace name; a later binding replaces an earlier one.</summary>
        /// <param name="prefix">The prefix.</param>
        /// <param name="namespaceName">The namespace name.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="prefix"/> is empty.</exception>
        public Builder WithNamespace(string prefix, string namespaceName)
        {
            _ = _inner.WithNamespace(prefix, namespaceName);
            return this;
        }

        /// <summary>Sets the default element namespace.</summary>
        /// <param name="namespaceName">The namespace name, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        public Builder WithDefaultElementNamespace(string? namespaceName)
        {
            _ = _inner.WithDefaultElementNamespace(namespaceName);
            return this;
        }

        /// <summary>Declares a variable of the host; its value is set on the evaluation context.</summary>
        /// <param name="name">The variable name.</param>
        /// <param name="declaredType">The declared sequence type, <see langword="null"/> for none.</param>
        /// <returns>This builder.</returns>
        public Builder WithVariable(XPathQName name, string? declaredType = null)
        {
            _ = _inner.WithVariable(name, declaredType);
            return this;
        }

        /// <summary>Adds a host function; it wins over a function of the same name and arity that the query declares.</summary>
        /// <param name="function">The function.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="function"/> is <see langword="null"/>.</exception>
        public Builder WithFunction(XPathHostFunction function)
        {
            _ = _inner.WithFunction(function);
            return this;
        }

        /// <summary>Adds a host library as the topmost layer of host functions.</summary>
        /// <param name="library">The library.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="library"/> is <see langword="null"/>.</exception>
        public Builder WithLibrary(XPathFunctionLibrary library)
        {
            _ = _inner.WithLibrary(library);
            return this;
        }

        /// <summary>Adds a host collation under its URI.</summary>
        /// <param name="collation">The collation.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="collation"/> is <see langword="null"/>.</exception>
        public Builder WithCollation(XPathCollation collation)
        {
            _ = _inner.WithCollation(collation);
            return this;
        }

        /// <summary>Sets the default collation.</summary>
        /// <param name="uri">The collation URI; an unknown one is reported by <see cref="Build"/> as <c>FOCH0002</c>.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="uri"/> is empty.</exception>
#pragma warning disable CA1054 // The collation URI is a string of the specification, which may be relative.
        public Builder WithDefaultCollation(string uri)
#pragma warning restore CA1054
        {
            _ = _inner.WithDefaultCollation(uri);
            return this;
        }

        /// <summary>Sets the deepest nesting of the query text.</summary>
        /// <param name="depth">The depth, from 1 to 200; the default is 100.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="depth"/> is out of range.</exception>
        public Builder WithMaxRecursionDepth(int depth)
        {
            _ = _inner.WithMaxRecursionDepth(depth);
            return this;
        }

        /// <summary>Sets the resolver of <c>import module</c>.</summary>
        /// <param name="resolver">The resolver, <see langword="null"/> to deny every import.</param>
        /// <returns>This builder.</returns>
        public Builder WithModuleResolver(IXQueryModuleResolver? resolver)
        {
            _moduleResolver = resolver;
            return this;
        }

        /// <summary>Opts in to schema awareness and sets the resolver of <c>import schema</c>; the engine reads no file or network resource for a schema by itself.</summary>
        /// <param name="resolver">The resolver, <see langword="null"/>, the default, keeps schema awareness off.</param>
        /// <returns>This builder.</returns>
        /// <remarks>This widens what a query can cause the host to load, so supply a resolver that serves only the schemas the host trusts. The text it returns is the schema of the <c>validate</c> expressions of the query, compiled by the host's validator on its own, with no request for a document that the text includes or imports. The <c>validate</c> expression of the main module needs a validator on the evaluation context too (<see cref="XQueryEvaluationContext.SchemaValidator"/>); library modules and <c>fn:load-xquery-module</c> are not schema aware yet.</remarks>
        public Builder WithSchemaResolver(IXQuerySchemaResolver? resolver)
        {
            _schemaResolver = resolver;
            return this;
        }

        /// <summary>Lets sequence types and the context item type of a main module use the types of its <c>import schema</c> declarations, with the validator of the host as the compiler of the schema.</summary>
        /// <param name="validator">The validator, for example the one of <c>ToXPathDocumentValidator</c> in the <c>NetEvolve.Schemas.Xsd</c> package; <see langword="null"/>, the default, keeps the imported types out of sequence types. It has no effect without <see cref="WithSchemaResolver"/>.</param>
        /// <returns>This builder.</returns>
        /// <remarks>
        /// <para>The validator compiles only the documents that the schema resolver returned for the declarations, on their own and without a resolver, so an <c>xs:include</c> or <c>xs:import</c> inside a document is denied and no schema location is followed; it asks the host for nothing new. An imported document that is not a schema for the namespace of its import, or that cannot be compiled, is the static error <c>XQST0059</c>.</para>
        /// <para>The <c>validate</c> expressions of the module use the schema that was compiled here, so that the nodes they return match the types of the query, when the validator of the evaluation context (<see cref="XQueryEvaluationContext.SchemaValidator"/>) is this validator. Library modules and <c>fn:load-xquery-module</c> do not see the types. A schema provider in the static context of the query is replaced for the main module while it imports a schema.</para>
        /// </remarks>
        public Builder WithSchemaTypeValidator(IXPathDocumentValidator? validator)
        {
            _schemaTypeValidator = validator;
            return this;
        }

        /// <summary>Sets the most library modules one compilation loads.</summary>
        /// <param name="count">The count, at least 1; the default is 16.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is below 1.</exception>
        public Builder WithMaxModuleCount(int count)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

            _maxModuleCount = count;
            return this;
        }

        /// <summary>Builds an immutable static context; later changes to this builder do not affect it.</summary>
        /// <returns>The context.</returns>
        /// <exception cref="XQueryException">The default collation is not registered (<c>FOCH0002</c>).</exception>
        public XQueryStaticContext Build()
        {
            try
            {
                return new(
                    _inner.Build(),
                    _version,
                    _moduleResolver,
                    _maxModuleCount,
                    _schemaResolver,
                    _schemaTypeValidator
                );
            }
            catch (XPathException exception)
            {
                throw new XQueryException(exception);
            }
        }
    }
}
