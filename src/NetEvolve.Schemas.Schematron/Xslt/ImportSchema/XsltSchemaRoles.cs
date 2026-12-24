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
/// <remarks>Limitation: a <c>schema-role</c> inside a subtree that a <c>use-when</c> below the top level excludes still counts.</remarks>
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

        var ok = true;
        var seen = new HashSet<XPathNode>();
        foreach (var declaration in modules.Declarations)
        {
            _ = imported.TryGetValue(declaration.Owner, out var roles);
            ok &= CheckTree(declaration.Element, roles, true, declaration.SystemId, seen, problems);
        }

        return ok;
    }

    private static bool CheckTree(
        XPathNode element,
        HashSet<string>? roles,
        bool withAncestors,
        string? systemId,
        HashSet<XPathNode> seen,
        IProblemSink problems
    )
    {
        var ok = true;
        if (seen.Add(element))
        {
            ok &= CheckElement(element, roles, systemId, problems);
        }

        // The root of the module can carry the attribute for every declaration below it.
        if (withAncestors)
        {
            for (
                var parent = element.Node.Parent;
                !parent.IsEmpty && parent.Kind == XmlNodeKind.Element;
                parent = parent.Parent
            )
            {
                var node = new XPathNode(parent);
                if (seen.Add(node))
                {
                    ok &= CheckElement(node, roles, systemId, problems);
                }
            }
        }

        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                ok &= CheckTree(new XPathNode(child), roles, false, systemId, seen, problems);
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
