namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using System;
using System.Text;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A simplified stylesheet module stands for an <c>xsl:stylesheet</c> with one template rule. Up to XSLT 3.0 (section 3.9) the
/// outermost element is a literal result element with <c>xsl:version</c>, and the rule matches <c>/</c>. In XSLT 4.0 the outermost
/// element is any instruction or literal result element, <c>xsl:version</c> is optional, <c>expand-text</c> defaults to
/// <c>yes</c>, and the rule matches <c>.</c> (#2908).
/// </summary>
internal static class XsltSimplifiedStylesheet
{
    private const string XsltNamespace = "http://www.w3.org/1999/XSL/Transform";

    /// <summary>Wraps a simplified stylesheet into the stylesheet that it stands for.</summary>
    /// <param name="element">The outermost element.</param>
    /// <param name="limits">The limits of the serialization of the element.</param>
    /// <param name="xslt4"><see langword="true"/> for the rules of XSLT 4.0.</param>
    /// <param name="wrapped">Receives the <c>xsl:stylesheet</c> element of the wrapper.</param>
    /// <returns><see langword="false"/> when the element is not a simplified stylesheet.</returns>
    internal static bool TryWrap(XPathNode element, XPathLimits limits, bool xslt4, out XmlNode wrapped)
    {
        wrapped = default;
        if (element.Tree is not { } tree)
        {
            return false;
        }

        var names = tree.Names;
        string? version = null;
        for (var attribute = element.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            if (
                string.Equals(names.GetString(name.NamespaceUri), XsltNamespace, StringComparison.Ordinal)
                && string.Equals(names.GetString(name.Local), "version", StringComparison.Ordinal)
            )
            {
                version = attribute.StringValue;
            }
        }

        if (
            (version is null && !xslt4)
            || XsltElementReader.IsXslt(element.Node, "stylesheet")
            || XsltElementReader.IsXslt(element.Node, "transform")
            || (xslt4 && XsltElementReader.IsXslt(element.Node, "package"))
        )
        {
            return false;
        }

        var text = new StringBuilder("<xsl:stylesheet xmlns:xsl=\"" + XsltNamespace + "\" version=\"")
            .Append(System.Security.SecurityElement.Escape(version ?? "4.0"))
            .Append('"');
        for (var ns = element.Node.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            var prefix = ns.Name.Local.IsEmpty ? string.Empty : names.GetString(ns.Name.Local);
            if (prefix is not ("xsl" or "xml"))
            {
                _ = text.Append(" xmlns")
                    .Append(prefix.Length == 0 ? "" : ":" + prefix)
                    .Append("=\"")
                    .Append(System.Security.SecurityElement.Escape(ns.StringValue))
                    .Append('"');
            }
        }

        var literal = SerializeFunction.SerializeItems(
            XdmSequence.Create(XdmItem.FromNode(element)),
            SerializationParameters.Default,
            limits
        );
        _ = text.Append(xslt4 ? "><xsl:template match=\".\" expand-text=\"yes\">" : "><xsl:template match=\"/\">")
            .Append(literal)
            .Append("</xsl:template></xsl:stylesheet>");
        var baseUri = element.Node.BaseUriString;
        wrapped = XmlDocumentLoader
            .LoadWithSystemId(
                text.ToString().AsSpan(),
                XmlDocumentLoader.WithSystemId(XmlReaderOptions.Default, baseUri),
                baseUri
            )
            .Document.FirstChild;
        return true;
    }
}
