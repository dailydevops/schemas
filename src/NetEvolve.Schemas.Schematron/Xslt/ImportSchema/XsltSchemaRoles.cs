namespace NetEvolve.Schemas.Schematron.Xslt.ImportSchema;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The rule of XSLT 4.0 section 3.12.1 (XTSE4045, #2907): under <c>xslt4</c> the value of every <c>[xsl:]schema-role</c> of a package must
/// match the <c>role</c> of some <c>xsl:import-schema</c> of the same package. The check does not need a schema importer.
/// </summary>
/// <remarks>Limitation: a <c>schema-role</c> inside a subtree that a <c>use-when</c> excludes still counts.</remarks>
internal static class XsltSchemaRoles
{
    /// <summary>Checks the roles that the declarations of the modules use.</summary>
    /// <param name="modules">The linked modules whose <c>use-when</c> conditions are applied.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <returns><see langword="true"/> when every role is imported.</returns>
    internal static bool Check(XsltModuleSet modules, IProblemSink problems)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(problems);

        var imported = RolesOf(modules);

        // The whole document of each declaration counts, not the declarations alone: the root of a module and the XSLT content of a
        // Schematron element such as a property carry roles too.
        var ok = true;
        var roots = new HashSet<XPathNode>();
        foreach (var declaration in modules.Declarations)
        {
            var root = declaration.Element.Node;
            while (!root.Parent.IsEmpty && root.Parent.Kind == XmlNodeKind.Element)
            {
                root = root.Parent;
            }

            var top = new XPathNode(root);
            if (roots.Add(top))
            {
                _ = imported.TryGetValue(declaration.Owner, out var roles);
                ok &= CheckTree(top, roles, declaration.SystemId, problems);
            }
        }

        return ok;
    }

    /// <summary>Checks the roles that the XSLT content of a property uses against the roles that the principal package imports.</summary>
    /// <param name="element">The XSLT element of the property.</param>
    /// <param name="modules">The linked modules, or <see langword="null"/> when the schema declares none.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <returns><see langword="true"/> when every role is imported.</returns>
    internal static bool CheckContent(XPathNode element, XsltModuleSet? modules, IProblemSink problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        HashSet<string>? roles = null;
        _ = modules is not null && RolesOf(modules).TryGetValue(XsltPackageViews.Principal, out roles);
        return CheckTree(element, roles, null, problems);
    }

    private static Dictionary<string, HashSet<string>> RolesOf(XsltModuleSet modules)
    {
        var imported = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var declaration in modules.Declarations)
        {
            var element = declaration.Element;
            if (
                !IsImportSchema(element)
                || !XsltElementReader.TryGetAttribute(element, XsltSchemaImports.RoleAttribute, out var role)
            )
            {
                continue;
            }

            if (!imported.TryGetValue(declaration.Owner, out var roles))
            {
                roles = new HashSet<string>(StringComparer.Ordinal);
                imported.Add(declaration.Owner, roles);
            }

            _ = roles.Add(role.Trim());
        }

        return imported;
    }

    private static bool CheckTree(XPathNode element, HashSet<string>? roles, string? systemId, IProblemSink problems)
    {
        var ok = CheckElement(element, roles, systemId, problems);
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                ok &= CheckTree(new XPathNode(child), roles, systemId, problems);
            }
        }

        return ok;
    }

    private static bool CheckElement(XPathNode element, HashSet<string>? roles, string? systemId, IProblemSink problems)
    {
        if (element.Tree is not { } tree)
        {
            return true;
        }

        if (XsltStandardScope.Read(element.Node, tree.Names, XsltStandardScope.SchemaRole) is not { } written)
        {
            return true;
        }

        var role = written.Trim();
        if (roles is not null && roles.Contains(role))
        {
            return true;
        }

        var problem = new SchematronProblem(
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The schema role '{role}' is not the role of any xsl:import-schema declaration of the package.",
            XsltElementResolver.LocationOf(element, systemId),
            "XTSE4045"
        );
        problems.Add(in problem);
        return false;
    }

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
}
