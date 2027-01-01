namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Collections.Generic;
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
/// <para>The cost is one compilation per assembly, and none for a schema that needs no change. There is no cache.</para>
/// </remarks>
internal static class XsdSchemaAssembly
{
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

            try
            {
                target = ValidatorAssembly.Create(
                    version,
                    recipe.DtdProcessing,
                    owner.ValidatorLimits,
                    new AssemblyResolver(owner.ValidatorResolver, resolver, origin),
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
        }

        return TryRootType(target, options, out var rootType) ? new Assembled(target, rootType, options) : null;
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
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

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

            return gated is null
                ? ResourceResult.Denied("The query has no resource resolver for schema documents.")
                : gated.Resolve(in request, cancellationToken);
        }
    }
}
