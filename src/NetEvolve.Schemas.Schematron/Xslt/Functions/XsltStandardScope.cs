namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The standard attributes of XSLT 2.0 section 3.5 that change the static context of the expressions of an element: the
/// <c>xpath-default-namespace</c> of the element or of its nearest ancestor that has one. An XSLT element carries the attribute without
/// a namespace, every other element carries <c>xsl:xpath-default-namespace</c>.
/// </summary>
internal static class XsltStandardScope
{
    /// <summary>The name of the attribute that gives the default namespace of element names in expressions.</summary>
    internal const string XPathDefaultNamespace = "xpath-default-namespace";

    /// <summary>Gets the scope of the expressions of an element: <paramref name="scope"/> with the in-scope default element namespace.</summary>
    /// <param name="element">The element.</param>
    /// <param name="scope">The scope of the element before its standard attributes.</param>
    /// <returns>The scope.</returns>
    internal static QueryStaticScope Apply(XPathNode element, QueryStaticScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        if (element.Tree is null)
        {
            return scope;
        }

        var names = element.Tree.Names;
        for (
            var current = element.Node;
            !current.IsEmpty && current.Kind == XmlNodeKind.Element;
            current = current.Parent
        )
        {
            var value = Read(current, names, XPathDefaultNamespace);
            if (value is not null)
            {
                return scope.WithDefaultElementNamespace(value.Trim());
            }
        }

        return scope;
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
