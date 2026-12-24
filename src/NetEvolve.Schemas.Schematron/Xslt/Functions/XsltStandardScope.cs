namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The standard attributes of XSLT 2.0 section 3.5 that change the static context of the expressions of an element: the
/// <c>xpath-default-namespace</c> and the <c>default-collation</c> of the element or of its nearest ancestor that has one. An XSLT element carries the attribute without
/// a namespace, every other element carries <c>xsl:xpath-default-namespace</c>.
/// </summary>
internal static class XsltStandardScope
{
    /// <summary>The name of the attribute that gives the default namespace of element names in expressions.</summary>
    internal const string XPathDefaultNamespace = "xpath-default-namespace";

    /// <summary>The name of the attribute that gives the list of default collation URIs (XSLT 2.0 section 3.6.1).</summary>
    internal const string DefaultCollation = "default-collation";

    /// <summary>The name of the attribute that selects the schema role of an element and its descendants (XSLT 4.0 section 3.12.1).</summary>
    internal const string SchemaRole = "schema-role";

    /// <summary>Gets the scope of the expressions of an element: <paramref name="scope"/> with the in-scope default element namespace and default collation.</summary>
    /// <param name="element">The element.</param>
    /// <param name="scope">The scope of the element before its standard attributes.</param>
    /// <param name="binding">The binding of the schema; only <c>xslt4</c> reads the <c>schema-role</c> and takes <c>##any</c> as the wildcard of <c>xpath-default-namespace</c>.</param>
    /// <returns>The scope.</returns>
    internal static QueryStaticScope Apply(XPathNode element, QueryStaticScope scope, IQueryBinding? binding = null)
    {
        ArgumentNullException.ThrowIfNull(scope);

        if (element.Tree is null)
        {
            return scope;
        }

        var names = element.Tree.Names;
        var namespaceFound = false;
        var collationFound = false;

        // The role is a standard attribute of XSLT 4.0 only; under the older bindings it stays without effect.
        var xslt4 = string.Equals(binding?.Name, "xslt4", StringComparison.Ordinal);
        var roleFound = !xslt4;
        for (
            var current = element.Node;
            !current.IsEmpty && current.Kind == XmlNodeKind.Element && !(namespaceFound && collationFound && roleFound);
            current = current.Parent
        )
        {
            // The nearest element that has the attribute decides, for each attribute on its own.
            var value = namespaceFound ? null : Read(current, names, XPathDefaultNamespace);
            if (value is not null)
            {
                var trimmed = value.Trim();
                scope = scope.WithDefaultElementNamespace(
                    xslt4 && string.Equals(trimmed, "##any", StringComparison.Ordinal)
                        ? QueryStaticScope.AnyElementNamespace
                        : trimmed
                );
                namespaceFound = true;
            }

            value = collationFound ? null : Read(current, names, DefaultCollation);
            if (value is not null)
            {
                scope = scope.WithDefaultCollation(value);
                collationFound = true;
            }

            value = roleFound ? null : Read(current, names, SchemaRole);
            if (value is not null)
            {
                scope = scope.WithSchemaRole(value.Trim());
                roleFound = true;
            }
        }

        return scope;
    }

    /// <summary>Gets the effective schema role of an element: the <c>[xsl:]schema-role</c> of its innermost ancestor-or-self that has one.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The role, or <see langword="null"/> for the unnamed role.</returns>
    internal static string? SchemaRoleOf(XPathNode element)
    {
        if (element.Tree is null)
        {
            return null;
        }

        var names = element.Tree.Names;
        for (
            var current = element.Node;
            !current.IsEmpty && current.Kind == XmlNodeKind.Element;
            current = current.Parent
        )
        {
            if (Read(current, names, SchemaRole) is { } value)
            {
                return value.Trim();
            }
        }

        return null;
    }

    /// <summary>
    /// Checks the <c>default-collation</c> of an XSLT element: a list without a URI that the binding supports is an unsupported construct
    /// (XTSE0125 in the specification). A literal result element checks its own attribute, so this one skips it.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="scope">The scope of the element.</param>
    /// <param name="binding">The binding that knows the collations, <see langword="null"/> for the built-in ones.</param>
    /// <param name="problems">The sink that receives the problem.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool CheckDefaultCollation(
        XPathNode element,
        QueryStaticScope scope,
        IQueryBinding? binding,
        IProblemSink problems
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(problems);

        if (element.Tree is null)
        {
            return true;
        }

        var names = element.Tree.Names;
        if (
            !string.Equals(
                names.GetString(element.Node.Name.NamespaceUri),
                XsltInstructionRegistry.Namespace,
                StringComparison.Ordinal
            )
        )
        {
            return true;
        }

        var value = Read(element.Node, names, DefaultCollation);
        if (value is null || QueryCollations.DefaultOf(binding, scope.WithDefaultCollation(value)) is not null)
        {
            return true;
        }

        XsltProblems.Report(
            problems,
            SchematronDiagnosticCodes.XsltUnsupported,
            $"The attribute 'default-collation' of the xsl:{names.GetString(element.Node.Name.Local)} element is not supported: none of its collation URIs is a collation that the binding supports; the codepoint collation always is.",
            element,
            "XTSE0125"
        );
        return false;
    }

    /// <summary>Reads a standard attribute of an element, which is in the XSLT namespace unless the element is an XSLT element.</summary>
    /// <param name="node">The element.</param>
    /// <param name="names">The name table of the tree.</param>
    /// <param name="local">The local name of the attribute.</param>
    /// <returns>The value, or <see langword="null"/> when the element does not have the attribute.</returns>
    internal static string? Read(XmlNode node, XmlNameTable names, string local)
    {
        var inXslt = string.Equals(
            names.GetString(node.Name.NamespaceUri),
            XsltInstructionRegistry.Namespace,
            StringComparison.Ordinal
        );
        for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            if (
                string.Equals(names.GetString(name.Local), local, StringComparison.Ordinal)
                && string.Equals(
                    names.GetString(name.NamespaceUri),
                    inXslt ? string.Empty : XsltInstructionRegistry.Namespace,
                    StringComparison.Ordinal
                )
            )
            {
                return attribute.StringValue;
            }
        }

        return XsltShadowAttributes.TryGet(node, local, !inXslt, out var shadow) ? shadow : null;
    }
}
