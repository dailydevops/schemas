namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Compilation;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Validation.Assembly;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>
/// Assembles the schema of <c>fn:xsd-validator</c> (Functions and Operators 4.0): the schema of the validator when the options ask for it, compiled
/// together with the documents of the options, and validates document, element, and attribute nodes against it.
/// </summary>
/// <remarks>
/// <para>
/// The imported schema is recompiled from the documents that the builder was given, so its own <c>xs:include</c> and <c>xs:import</c> go through the
/// resolver of the builder, while every other document goes through the resolver of the options, which applies <c>trust-external</c>. A validator whose
/// schema needs no change is used as it is. Limitations: a request for the version 1.1 of a validator built for 1.0 compiles the same documents as 1.1;
/// <c>target-namespace</c> only names namespaces that the imported schema defines, and then brings in the whole imported schema.
/// </para>
/// <para>
/// The cost is one compilation per assembly, and none for a schema that needs no change. Every schema that is assembled gives its types handles in the
/// process-wide type registry, so identical calls would grow it without bound (#3727). A schema is therefore reused when, and only when, the same validator
/// assembles it again from the same version, the same choice about the imported schema, and the same documents of the option <c>schema</c> (ordered, with
/// base URIs), and when the assembly asked no resolver for anything: neither the resolver of the query nor the one of the validator. A schema that loaded
/// a resource (the option <c>schema-location</c>, or an <c>xs:include</c> or <c>xs:import</c> that was served) is never kept, so a resolver is consulted on
/// every call and can refuse. The options that only select how a node is assessed (mode, type, flags, hint resolver) are not part of the schema and are
/// applied per call. The cache belongs to the validator instance and dies with it; it keeps at most <see cref="MaxSchemasPerValidator"/> schemas, and a call
/// beyond that is compiled without being kept.
/// </para>
/// </remarks>
internal static class XsdSchemaAssembly
{
    private const int MaxSchemasPerValidator = 32;

    private static readonly ConditionalWeakTable<XsdValidator, SchemaCache> Cache = new();

    internal static IXPathAssembledSchema? Assemble(
        XsdValidator owner,
        XPathXsdValidatorOptions options,
        IResourceResolver? resolver,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var imported = owner.Schema;
        var recipe = owner.Recipe;
        if (imported is null || recipe is null)
        {
            return null;
        }

        for (var i = 0; i < options.TargetNamespaces.Count; i++)
        {
            if (!imported.DefinesNamespace(options.TargetNamespaces[i]))
            {
                return null;
            }
        }

        var includeImported = options.UseImportedSchema || options.TargetNamespaces.Count > 0;
        var version = options.RequiresXsd11 ? XsdVersion.V11 : owner.Version;
        if (version < owner.Version)
        {
            version = owner.Version;
        }

        var target = owner;
        var extra = options.Schemas.Count + options.SchemaLocations.Count;
        if (extra > 0 || !includeImported || version != owner.Version)
        {
            var cache =
                options.SchemaLocations.Count == 0 ? Cache.GetValue(owner, static _ => new SchemaCache()) : null;
            var key = cache is null ? null : KeyOf(version, includeImported, options.Schemas);
            if (key is not null && cache!.TryGet(key, out var known))
            {
                target = known;
            }
            else
            {
                var inputs = new List<SchemaInput>();
                var origin = new HashSet<string>(StringComparer.Ordinal);
                if (includeImported)
                {
                    for (var i = 0; i < recipe.Inputs.Count; i++)
                    {
                        inputs.Add(recipe.Inputs[i]);
                        if (recipe.Inputs[i].BaseUri is { } baseUri)
                        {
                            _ = origin.Add(baseUri);
                        }

                        if (recipe.Inputs[i].Location is { } location)
                        {
                            _ = origin.Add(location);
                        }
                    }
                }

                for (var i = 0; i < options.Schemas.Count; i++)
                {
                    inputs.Add(SchemaInput.FromChars(options.Schemas[i].Text.AsMemory(), options.Schemas[i].BaseUri));
                }

                for (var i = 0; i < options.SchemaLocations.Count; i++)
                {
                    inputs.Add(SchemaInput.FromLocation(options.SchemaLocations[i], null));
                }

                var assemblyResolver = new AssemblyResolver(owner.ValidatorResolver, resolver, origin);
                try
                {
                    target = ValidatorAssembly.Create(
                        version,
                        recipe.DtdProcessing,
                        owner.ValidatorLimits,
                        assemblyResolver,
                        inputs,
                        cancellationToken,
                        false,
                        recipe.Deviations,
                        recipe.Psvi,
                        recipe.Xml11Processing,
                        recipe.UnboundedTemporal
                    );
                }
                catch (SchemaCompilationException)
                {
                    return null;
                }

                // A schema that no resolver took part in does not depend on one, so it is the same for every caller of this validator.
                if (key is not null && assemblyResolver.Requests == 0)
                {
                    // The kept schema outlives this query, so it must not hold on to the resolver of the query.
                    assemblyResolver.DropQueryResolver();
                    target = cache!.Keep(key, target);
                }
            }
        }

        return TryRootType(target, options, out var rootType) ? new Assembled(target, rootType, options) : null;
    }

    // The length of each text comes first, so two different lists of documents never give the same key; a missing base URI differs from an empty one.
    private static string KeyOf(XsdVersion version, bool includeImported, IReadOnlyList<XPathXsdSchemaDocument> schemas)
    {
        var key = new StringBuilder();
        _ = key.Append((int)version).Append(includeImported ? 'i' : 'n');
        for (var i = 0; i < schemas.Count; i++)
        {
            var text = schemas[i].Text;
            var baseUri = schemas[i].BaseUri;
            _ = key.Append('|').Append(text.Length).Append(':').Append(text);
            _ = baseUri is null ? key.Append('-') : key.Append('+').Append(baseUri.Length).Append(':').Append(baseUri);
        }

        return key.ToString();
    }

    private sealed class SchemaCache
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, XsdValidator> _schemas = new(StringComparer.Ordinal);

        public bool TryGet(string key, out XsdValidator schema)
        {
            lock (_gate)
            {
                return _schemas.TryGetValue(key, out schema!);
            }
        }

        // Two callers can compile the same schema at once; the first one is kept, and the other is dropped before any of its types got a handle.
        public XsdValidator Keep(string key, XsdValidator schema)
        {
            lock (_gate)
            {
                if (_schemas.TryGetValue(key, out var known))
                {
                    return known;
                }

                if (_schemas.Count < MaxSchemasPerValidator)
                {
                    _schemas[key] = schema;
                }

                return schema;
            }
        }
    }

    // The type of a type mode is a simple or a complex type of the schema; the other modes have none.
    private static bool TryRootType(XsdValidator target, XPathXsdValidatorOptions options, out IXsdComponent? rootType)
    {
        rootType = null;
        if (options.Mode != XPathXsdMode.ByType)
        {
            return true;
        }

        var set = target.Schema;
        var name = new XPathQName(options.TypeNamespace ?? string.Empty, options.TypeLocalName ?? string.Empty);
        return set is not null
            && (
                set.TryGet(XsdComponentKind.SimpleType, name, out rootType)
                || set.TryGet(XsdComponentKind.ComplexType, name, out rootType)
            );
    }

    private sealed class Assembled(XsdValidator target, IXsdComponent? rootType, XPathXsdValidatorOptions options)
        : IXPathTypedSchema
    {
        private readonly TreeValidator _tree = target.Tree;
        private readonly XsdSchemaSet? _schema = target.Schema;

        public IXPathSchemaProvider TypeProvider => target.XPathSchemaProvider;

        public IXPathAssembledSchema? ForOptions(XPathXsdValidatorOptions other) =>
            TryRootType(target, other, out var type) ? new Assembled(target, type, other) : null;

        public XPathXsdOutcome Validate(XmlNode node, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (node.Kind == XmlNodeKind.Attribute)
            {
                return XsdAttributeAssessment.Validate(_tree, _schema, rootType, options, node, cancellationToken);
            }

            var result = _tree.ValidateLoaded(
                node,
                options.UseXsiSchemaLocation ? options.HintResolver : null,
                options.Mode == XPathXsdMode.Lax,
                rootType,
                cancellationToken,
                detachElement: true
            );
            var valid = result.Result.IsValid;
            var issues = new List<XPathXsdIssue>();
            if (!valid && options.ReturnErrorDetails)
            {
                foreach (var issue in result.Result.Issues)
                {
                    if (issue.Severity == IssueSeverity.Error)
                    {
                        issues.Add(
                            new XPathXsdIssue(
                                issue.Message,
                                issue.Constraint,
                                issue.Location.Source,
                                issue.Location.Line,
                                issue.Location.Column
                            )
                        );
                    }
                }
            }

            if (!valid || !options.ReturnTypedNode)
            {
                return new XPathXsdOutcome(valid, null, default, issues);
            }

            // A document node is the root of its copy; an element is the parentless root of a fragment.
            return new XPathXsdOutcome(
                true,
                new XPathValidatedDocument(result.Document, result),
                result.Document.Document,
                issues
            );
        }
    }

    // The documents that the imported schema was built from keep their resolver; every other request is the one of the options.
    private sealed class AssemblyResolver(IResourceResolver original, IResourceResolver? gated, HashSet<string> origin)
        : IResourceResolver
    {
        private IResourceResolver? _gated = gated;
        private int _requests;

        /// <summary>Gets the number of requests the assembly made, whatever the answer was.</summary>
        public int Requests => Volatile.Read(ref _requests);

        /// <summary>Forgets the resolver of the query; every later request that needs it is denied.</summary>
        public void DropQueryResolver() => _gated = null;

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = Interlocked.Increment(ref _requests);

            if (
                (request.BaseUri is { } baseUri && origin.Contains(baseUri))
                || (request.BaseUri is null && origin.Contains(request.Reference))
            )
            {
                var found = original.Resolve(in request, cancellationToken);
                if (found.Status == ResourceStatus.Found && found.SystemId is { } systemId)
                {
                    _ = origin.Add(systemId);
                }

                return found;
            }

            return _gated is { } query
                ? query.Resolve(in request, cancellationToken)
                : ResourceResult.Denied("The query has no resource resolver for schema documents.");
        }
    }
}
