namespace NetEvolve.Schemas.Schematron.Xslt.Registry;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Diagnostics;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The attributes that XSLT 4.0 adds to an instruction and that no instruction reads yet (#2880, design #51 decision 3). Under
/// <c>xslt4</c> a stylesheet that uses one fails the build with an error that names the instruction and the attribute; an
/// attribute that is not listed here is read, or is not new in XSLT 4.0. An entry goes away when the attribute is implemented.
/// </summary>
/// <remarks>The position of the error is the start tag of the element: the Xml package delivers no position for attributes.</remarks>
internal static class XsltUnreadAttributes
{
    private static readonly Dictionary<string, string[]> ByElement = new(StringComparer.Ordinal)
    {
        ["when"] = ["select"],
        ["otherwise"] = ["select"],
        ["text"] = ["select", "cdata"],
        ["value-of"] = ["cdata"],
        ["for-each-group"] = ["split-when", "merge-when"],
        ["analyze-string"] = ["compiled-regex"],
        ["matching-substring"] = ["select"],
        ["non-matching-substring"] = ["select"],
        ["sequence"] = ["as"],
    };

    // The elements that the compiler of their parent reads without passing them through the registry.
    private static readonly Dictionary<string, string[]> ChildrenOf = new(StringComparer.Ordinal)
    {
        ["choose"] = ["when", "otherwise"],
        ["analyze-string"] = ["matching-substring", "non-matching-substring"],
    };

    // The children that a parent compiles in its own scope: the schema-role of such a child cannot reach its expressions (#2907). A child
    // can have children of this kind itself (the merge keys of a merge source).
    private static readonly Dictionary<string, string[]> RoleChildrenOf = new(StringComparer.Ordinal)
    {
        ["choose"] = ["when", "otherwise"],
        ["switch"] = ["when", "otherwise"],
        ["analyze-string"] = ["matching-substring", "non-matching-substring"],
        ["for-each"] = ["sort"],
        ["for-each-group"] = ["sort"],
        ["perform-sort"] = ["sort"],
        ["apply-templates"] = ["sort", "with-param"],
        ["call-template"] = ["with-param"],
        ["next-match"] = ["with-param"],
        ["apply-imports"] = ["with-param"],
        ["next-iteration"] = ["with-param"],
        ["iterate"] = ["param", "on-completion"],
        ["try"] = ["catch"],
        ["merge"] = ["merge-source"],
        ["merge-source"] = ["merge-key"],
    };

    /// <summary>Checks an element and the children that its compiler reads on its own.</summary>
    /// <param name="element">The element.</param>
    /// <param name="binding">The binding of the schema; only <c>xslt4</c> is checked.</param>
    /// <param name="systemId">The system identifier of the module that holds the element, or <see langword="null"/>.</param>
    /// <param name="problems">Receives the problem.</param>
    /// <returns><see langword="false"/> when an unread attribute was reported.</returns>
    internal static bool Check(XPathNode element, IQueryBinding? binding, string? systemId, IProblemSink problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        if (
            element.Tree is null
            || element.Kind != XdmNodeKind.Element
            || !string.Equals(binding?.Name, "xslt4", StringComparison.Ordinal)
        )
        {
            return true;
        }

        var names = element.Tree.Names;
        if (!IsXslt(element.Node, names))
        {
            return true;
        }

        var local = names.GetString(element.Node.Name.Local);
        if (!CheckAnyNamespace(element, local, systemId, problems) || !CheckOne(element, local, systemId, problems))
        {
            return false;
        }

        return CheckChildren(element, local, systemId, problems);
    }

    private static bool CheckChildren(XPathNode element, string local, string? systemId, IProblemSink problems)
    {
        _ = ChildrenOf.TryGetValue(local, out var read);
        _ = RoleChildrenOf.TryGetValue(local, out var roleOnly);
        if (read is null && roleOnly is null)
        {
            return true;
        }

        var names = element.Tree!.Names;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind != XmlNodeKind.Element || !IsXslt(child, names))
            {
                continue;
            }

            var childLocal = names.GetString(child.Name.Local);
            var node = new XPathNode(child);
            if (
                (
                    read is not null
                    && Array.IndexOf(read, childLocal) >= 0
                    && !CheckOne(node, childLocal, systemId, problems)
                )
                || (
                    roleOnly is not null
                    && Array.IndexOf(roleOnly, childLocal) >= 0
                    && (
                        !CheckSchemaRole(node, childLocal, systemId, problems)
                        || !CheckChildren(node, childLocal, systemId, problems)
                    )
                )
            )
            {
                return false;
            }
        }

        return true;
    }

    private static bool CheckSchemaRole(XPathNode element, string local, string? systemId, IProblemSink problems)
    {
        var names = element.Tree!.Names;
        for (var found = element.Node.FirstAttribute; !found.IsEmpty; found = found.NextAttribute)
        {
            if (
                found.Name.NamespaceUri.IsEmpty
                && string.Equals(names.GetString(found.Name.Local), "schema-role", StringComparison.Ordinal)
            )
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.XsltUnsupported,
                        $"The XSLT 4.0 attribute 'schema-role' of 'xsl:{local}' is not supported: its parent compiles it in its own scope.",
                        XsltElementResolver.LocationOf(element, systemId)
                    )
                );
                return false;
            }
        }

        return true;
    }

    // The value ##any of xpath-default-namespace (XSLT 4.0, 5.2.1) needs a wildcard default element namespace that the XPath engine lacks (#2908).
    private static bool CheckAnyNamespace(XPathNode element, string local, string? systemId, IProblemSink problems)
    {
        for (var found = element.Node.FirstAttribute; !found.IsEmpty; found = found.NextAttribute)
        {
            if (
                found.Name.NamespaceUri.IsEmpty
                && string.Equals(
                    element.Tree!.Names.GetString(found.Name.Local),
                    "xpath-default-namespace",
                    StringComparison.Ordinal
                )
                && string.Equals(found.StringValue.Trim(), "##any", StringComparison.Ordinal)
            )
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.XsltUnsupported,
                        $"The value '##any' of the XSLT 4.0 attribute 'xpath-default-namespace' of 'xsl:{local}' is not supported.",
                        XsltElementResolver.LocationOf(element, systemId)
                    )
                );
                return false;
            }
        }

        return true;
    }

    private static bool CheckOne(XPathNode element, string local, string? systemId, IProblemSink problems)
    {
        if (!ByElement.TryGetValue(local, out var attributes))
        {
            return true;
        }

        var names = element.Tree!.Names;
        foreach (var attribute in attributes)
        {
            for (var found = element.Node.FirstAttribute; !found.IsEmpty; found = found.NextAttribute)
            {
                if (
                    found.Name.NamespaceUri.IsEmpty
                    && string.Equals(names.GetString(found.Name.Local), attribute, StringComparison.Ordinal)
                )
                {
                    problems.Add(
                        new SchematronProblem(
                            SchematronDiagnosticCodes.XsltUnsupported,
                            $"The XSLT 4.0 attribute '{attribute}' of 'xsl:{local}' is not supported.",
                            XsltElementResolver.LocationOf(element, systemId)
                        )
                    );
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsXslt(XmlNode node, XmlNameTable names) =>
        string.Equals(
            names.GetString(node.Name.NamespaceUri),
            XsltInstructionRegistry.Namespace,
            StringComparison.Ordinal
        );
}
