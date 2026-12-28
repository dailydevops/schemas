namespace NetEvolve.Schemas.Schematron.Xslt.ImportSchema;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Schematron.Loading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.XInclude;

/// <summary>
/// Imports the schemas that the <c>xsl:import-schema</c> declarations of a build name (#23, slice 1): each <see langword="schema-location"/> is
/// fetched through the resolver of the build, so the deny-by-default policy and the resource limits apply, and handed to the importer of the
/// host. Under <c>xslt3</c> the providers of all declarations answer as one; under <c>xslt4</c> the declarations are grouped by their
/// <c>role</c> (XSLT 4.0 section 3.12.1, #2907) and each role answers on its own. The role never reaches the importer.
/// </summary>
/// <remarks>Limitation: the declarations of a used package count as those of the principal schema.</remarks>
internal static class XsltSchemaImports
{
    internal const string LocationAttribute = "schema-location";

    internal const string RoleAttribute = "role";

    /// <summary>The schemas that a build imported: the unnamed role, and under <c>xslt4</c> every named role.</summary>
    internal sealed class Imported(
        IXPathSchemaProvider? defaultProvider,
        IReadOnlyDictionary<string, IXPathSchemaProvider>? roles
    )
    {
        /// <summary>Gets the provider of the declarations without a <c>role</c>, or <see langword="null"/> for none.</summary>
        internal IXPathSchemaProvider? Default { get; } = defaultProvider;

        /// <summary>Gets the provider of each named role, or <see langword="null"/> when the roles are not distinguished.</summary>
        internal IReadOnlyDictionary<string, IXPathSchemaProvider>? Roles { get; } = roles;
    }

    // The `as` of a declaration is parsed from the element alone, without a binding, so the imported types are kept per module tree.
    // ponytail: keyed by the tree; a tree that two concurrent builds share with different importers sees the last registration.
    private static readonly ConditionalWeakTable<object, Imported> Providers = new();

    /// <summary>Gets the schema types that the build imported for the module that holds an element, for the schema role of the element.</summary>
    /// <param name="element">The element of a stylesheet module.</param>
    /// <returns>The provider, or <see langword="null"/> when the build imported no schema for the role.</returns>
    internal static IXPathSchemaProvider? ProviderOf(XPathNode element)
    {
        if (element.Tree is not { } tree || !Providers.TryGetValue(tree, out var imported))
        {
            return null;
        }

        if (imported.Roles is null)
        {
            return imported.Default;
        }

        return XsltStandardScope.SchemaRoleOf(element) is { } role
            ? (imported.Roles.TryGetValue(role, out var ofRole) ? ofRole : null)
            : imported.Default;
    }

    /// <summary>Gets the validator of <c>validation="strict|lax"</c>: the one schema that the build imported without a <c>role</c>.</summary>
    /// <param name="element">The element of a stylesheet module.</param>
    /// <returns>The validator, or <see langword="null"/> for none, several schemas, or an importer whose provider cannot validate.</returns>
    internal static IXPathDocumentValidator? ValidatorOf(XPathNode element) =>
        element.Tree is { } tree && Providers.TryGetValue(tree, out var imported)
            ? imported.Default as IXPathDocumentValidator
            : null;

    /// <summary>Imports every declaration of the linked modules.</summary>
    /// <param name="modules">The linked modules whose <c>use-when</c> conditions are applied.</param>
    /// <param name="settings">The settings of the build; the caller checked that an importer is registered.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="roles"><see langword="true"/> under <c>xslt4</c>, where the <c>role</c> of a declaration selects its group.</param>
    /// <param name="imported">The imported schemas, or <see langword="null"/> when no declaration imports a schema.</param>
    /// <returns><see langword="true"/> when every declaration was imported.</returns>
    internal static bool TryImport(
        XsltModuleSet modules,
        BuildSettings settings,
        IProblemSink problems,
        bool roles,
        out Imported? imported
    )
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(problems);

        imported = null;
        var importer = settings.SchemaImporter!;
        var fetcher = new IncludeFetcher(settings.Resolver, settings.Limits);
        var providers = new List<IXPathSchemaProvider>();
        var byRole = new Dictionary<string, List<IXPathSchemaProvider>>(StringComparer.Ordinal);
        var seen = new HashSet<XPathNode>();
        var ok = true;
        foreach (var declaration in modules.Declarations)
        {
            var element = declaration.Element;
            if (
                !IsImportSchema(element)
                || !seen.Add(element)
                || !XsltElementReader.TryGetAttribute(element, LocationAttribute, out var location)
            )
            {
                continue;
            }

            var at = XsltElementResolver.LocationOf(element, declaration.SystemId);
            if (
                fetcher.TryFetch(
                    location,
                    declaration.SystemId ?? element.Node.DocumentUri?.OriginalString,
                    at,
                    settings.CancellationToken,
                    out var content,
                    out var systemId,
                    out var problem
                ) != FetchStatus.Found
            )
            {
                problems.Add(in problem);
                ok = false;
                continue;
            }

            var namespaceName = XsltElementReader.TryGetAttribute(element, "namespace", out var value) ? value : null;
            var group = providers;
            if (roles && XsltElementReader.TryGetAttribute(element, RoleAttribute, out var role))
            {
                var key = role.Trim();
                if (!byRole.TryGetValue(key, out group))
                {
                    group = [];
                    byRole.Add(key, group);
                }
            }

            try
            {
                group.Add(importer.Import(new SchematronSchemaImportRequest(namespaceName, systemId, content)));
            }
            catch (SchemaCompilationException exception)
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.ModuleInvalid,
                        $"The schema '{systemId}' of xsl:import-schema is invalid: {exception.Message}",
                        at
                    )
                );
                ok = false;
            }
        }

        if (providers.Count > 0 || byRole.Count > 0)
        {
            Dictionary<string, IXPathSchemaProvider>? combined = null;
            if (roles)
            {
                combined = new Dictionary<string, IXPathSchemaProvider>(byRole.Count, StringComparer.Ordinal);
                foreach (var pair in byRole)
                {
                    combined.Add(pair.Key, Combine(pair.Value)!);
                }
            }

            imported = new Imported(Combine(providers), combined);
            foreach (var declaration in modules.Declarations)
            {
                if (declaration.Element.Tree is { } tree)
                {
                    _ = Providers.Remove(tree);
                    Providers.Add(tree, imported);
                }
            }
        }

        return ok;
    }

    private static IXPathSchemaProvider? Combine(List<IXPathSchemaProvider> providers) =>
        providers.Count switch
        {
            0 => null,
            1 => providers[0],
            _ => new CompositeSchemaProvider(providers),
        };

    private static bool IsImportSchema(XPathNode element)
    {
        if (element.Tree is not { } tree)
        {
            return false;
        }

        var names = tree.Names;
        var name = element.Node.Name;
        return !name.NamespaceUri.IsEmpty
            && string.Equals(
                names.GetString(name.NamespaceUri),
                XsltInstructionRegistry.Namespace,
                StringComparison.Ordinal
            )
            && string.Equals(names.GetString(name.Local), "import-schema", StringComparison.Ordinal);
    }

    // The first provider that defines a name answers; the declarations of two schemas do not share a name unless they share a namespace.
    private sealed class CompositeSchemaProvider(IReadOnlyList<IXPathSchemaProvider> providers) : IXPathSchemaProvider
    {
        public bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type)
        {
            foreach (var provider in providers)
            {
                if (provider.TryGetSimpleType(in name, out type))
                {
                    return true;
                }
            }

            type = null;
            return false;
        }

        public bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration)
        {
            foreach (var provider in providers)
            {
                if (provider.TryGetElementDeclaration(in name, out declaration))
                {
                    return true;
                }
            }

            declaration = null;
            return false;
        }

        public bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration)
        {
            foreach (var provider in providers)
            {
                if (provider.TryGetAttributeDeclaration(in name, out declaration))
                {
                    return true;
                }
            }

            declaration = null;
            return false;
        }
    }
}
