namespace NetEvolve.Schemas.XPath.Tests.Unit.Interop;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;

/// <summary>The shared documents and reference navigators of the navigator contract tests (#2702).</summary>
internal static class NavigatorCorpus
{
    /// <summary>The system identifier the reference documents are loaded with.</summary>
    internal const string DocumentUri = "http://doc.example/x.xml";

    /// <summary>
    /// Every node kind, two namespace declarations, a default namespace undeclaration, an <c>xml:base</c> attribute, whitespace in
    /// all its forms, and an empty element next to an element with empty content.
    /// </summary>
    internal const string Mixed =
        "<!--c0--><r xmlns=\"urn:d\" xmlns:p=\"urn:p\" xml:base=\"http://ex/b/\" a=\"1\" p:b=\"2\">\n"
        + "  <p:e xmlns=\"\">text<?pi data?></p:e>\n"
        + "  <!--c-->\n"
        + "  <s>  </s><u xml:space=\"preserve\">  </u><n/><m></m></r>";

    /// <summary>A small document without whitespace nodes, for the cursor tests.</summary>
    internal const string Compact =
        "<a xmlns:p=\"urn:p\" id=\"1\" p:k=\"2\"><b>t1</b><!--c--><?pi d?><b>t2<i>x</i>t3</b><p:e/></a>";

    /// <summary>The named reference navigators over one document, each created from a fresh load.</summary>
    internal static IEnumerable<(string Name, XPathNavigator Navigator)> References(string xml)
    {
        yield return ("XPathDocument", FromXPathDocument(xml));
        yield return ("XDocument", FromXDocument(xml));
        yield return ("XmlDocument", FromXmlDocument(xml));
    }

    /// <summary>Loads a document the way a caller that keeps whitespace does; the reference for node kinds and whitespace.</summary>
    internal static XPathNavigator FromXPathDocument(string xml)
    {
        using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings(), DocumentUri);
        return new XPathDocument(reader, XmlSpace.Preserve).CreateNavigator();
    }

    internal static XPathNavigator FromXDocument(string xml) =>
        XDocument.Parse(xml, LoadOptions.PreserveWhitespace).CreateNavigator();

    internal static XPathNavigator FromXmlDocument(string xml)
    {
        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null! };
        document.LoadXml(xml);
        return document.CreateNavigator()!;
    }

    /// <summary>Renders the tree under a navigator, one line per node: node type, name, value, attributes, and the namespace set.</summary>
    internal static string Dump(XPathNavigator navigator, bool includeNamespaces = true)
    {
        var cursor = navigator.Clone();
        cursor.MoveToRoot();
        var sb = new StringBuilder();
        Walk(cursor, 0, sb, includeNamespaces);
        return sb.ToString();
    }

    private static void Walk(XPathNavigator node, int depth, StringBuilder sb, bool includeNamespaces)
    {
        sb.Append(' ', depth * 2)
            .Append(node.NodeType)
            .Append(' ')
            .Append(node.Name)
            .Append('|')
            .Append(node.NamespaceURI)
            .Append('=')
            .Append(
                node.NodeType == XPathNodeType.Element
                    ? string.Empty
                    : node.Value.Replace("\n", "\\n", StringComparison.Ordinal)
            )
            .Append('\n');
        if (node.NodeType == XPathNodeType.Element)
        {
            if (includeNamespaces)
            {
                var ns = node.Clone();
                var names = new List<string>();
                if (ns.MoveToFirstNamespace(XPathNamespaceScope.ExcludeXml))
                {
                    do
                    {
                        names.Add(ns.LocalName + "=" + ns.Value);
                    } while (ns.MoveToNextNamespace(XPathNamespaceScope.ExcludeXml));
                }

                names.Sort(string.CompareOrdinal);
                sb.Append(' ', (depth * 2) + 1).Append("ns ").Append(string.Join(",", names)).Append('\n');
            }

            var attribute = node.Clone();
            if (attribute.MoveToFirstAttribute())
            {
                do
                {
                    sb.Append(' ', (depth * 2) + 1)
                        .Append('@')
                        .Append(attribute.Name)
                        .Append('|')
                        .Append(attribute.NamespaceURI)
                        .Append('=')
                        .Append(attribute.Value)
                        .Append('\n');
                } while (attribute.MoveToNextAttribute());
            }
        }

        var child = node.Clone();
        if (child.MoveToFirstChild())
        {
            do
            {
                Walk(child, depth + 1, sb, includeNamespaces);
            } while (child.MoveToNext());
        }
    }
}
