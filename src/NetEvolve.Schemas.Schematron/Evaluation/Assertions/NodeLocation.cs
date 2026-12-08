namespace NetEvolve.Schemas.Schematron.Evaluation.Assertions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>The position and the SVRL location path of a reported node (design #137 AP-14).</summary>
/// <remarks>
/// Limitations: the Xml package records positions for elements only, so an attribute, text, comment, or processing instruction
/// node reports the position of its parent element, and a document node reports 0, 0. The location path is built recursively, so
/// its depth is bounded by the nesting depth that the reader limits. Each step counts its preceding siblings, so reporting every
/// child of one parent would cost O(n²) in the child count; a <see cref="SiblingMemo"/> owned by the run continues the count
/// of the previous path at each depth, so findings in document order cost the distance to the previous reported sibling. A literal in the path uses the quote that its text does not contain and
/// XPath 1.0 has no escape, so a namespace name that holds both an apostrophe and a quotation mark is written with the
/// apostrophe quote and the path then does not parse; it is not rewritten because no escape exists.
/// </remarks>
internal static class NodeLocation
{
    /// <summary>Gets the line and column of an element, of the parent element for any other node, and 0, 0 for a document node.</summary>
    /// <param name="node">The reported node.</param>
    /// <param name="source">The system identifier of the instance, or <see langword="null"/>.</param>
    /// <returns>The location.</returns>
    internal static DocumentLocation Of(in XPathNode node, string? source)
    {
        var xml = node.Node;
        if (xml.Tree is not XmlDocumentTree tree)
        {
            return new DocumentLocation(source, 0, 0);
        }

        var element = xml.Kind == XmlNodeKind.Element ? xml : xml.Parent;
        if (element.IsEmpty || element.Kind != XmlNodeKind.Element)
        {
            return new DocumentLocation(source, 0, 0);
        }

        var position = tree.GetPosition(element.Index);
        return new DocumentLocation(source, position.Line, position.Column, position.CharOffset);
    }

    /// <summary>Appends the location path that XPath 1.0 and 2.0 processors evaluate to the node.</summary>
    /// <param name="node">The reported node.</param>
    /// <param name="into">The sink that receives the path.</param>
    /// <param name="memo">The per-run memo that continues sibling counts, or <see langword="null"/> to count from the first child.</param>
    internal static void AppendPath(in XPathNode node, TextSink into, SiblingMemo? memo = null)
    {
        ArgumentNullException.ThrowIfNull(into);

        var xml = node.Node;
        if (xml.Kind == XmlNodeKind.Document)
        {
            into.Text("/".AsSpan());
            return;
        }

        _ = AppendStep(xml, into, memo);
    }

    private static int AppendStep(XmlNode node, TextSink into, SiblingMemo? memo)
    {
        var parent = node.Parent;
        var depth = 0;
        if (!parent.IsEmpty && parent.Kind != XmlNodeKind.Document)
        {
            depth = AppendStep(parent, into, memo) + 1;
        }

        var names = node.Tree!.Names;
        switch (node.Kind)
        {
            case XmlNodeKind.Element:
                into.Text("/*[local-name()=".AsSpan());
                AppendLiteral(names.GetString(node.Name.Local), into);
                into.Text(" and namespace-uri()=".AsSpan());
                AppendLiteral(names.GetString(node.Name.NamespaceUri), into);
                into.Text("][".AsSpan());
                into.Integer(Position(node, parent, depth, memo));
                into.Text("]".AsSpan());
                break;
            case XmlNodeKind.Attribute:
                into.Text("/@*[local-name()=".AsSpan());
                AppendLiteral(names.GetString(node.Name.Local), into);
                into.Text(" and namespace-uri()=".AsSpan());
                AppendLiteral(names.GetString(node.Name.NamespaceUri), into);
                into.Text("]".AsSpan());
                break;
            case XmlNodeKind.Text:
                into.Text("/text()[".AsSpan());
                into.Integer(Position(node, parent, depth, memo));
                into.Text("]".AsSpan());
                break;
            case XmlNodeKind.Comment:
                into.Text("/comment()[".AsSpan());
                into.Integer(Position(node, parent, depth, memo));
                into.Text("]".AsSpan());
                break;
            case XmlNodeKind.ProcessingInstruction:
                into.Text("/processing-instruction(".AsSpan());
                AppendLiteral(names.GetString(node.Name.Local), into);
                into.Text(")[".AsSpan());
                into.Integer(Position(node, parent, depth, memo));
                into.Text("]".AsSpan());
                break;
            default:
                break;
        }

        return depth;
    }

    // A literal uses the quote that its text does not contain; XPath 1.0 has no escape.
    private static void AppendLiteral(string text, TextSink into)
    {
        var quote = text.AsSpan().IndexOf('\'') >= 0 ? "\"" : "'";
        into.Text(quote.AsSpan());
        into.Text(text.AsSpan());
        into.Text(quote.AsSpan());
    }

    // The one-based index among the siblings of the same kind and expanded name, as an XPath predicate counts them.
    private static int Position(XmlNode node, XmlNode parent, int depth, SiblingMemo? memo)
    {
        var hasName = node.Kind is XmlNodeKind.Element or XmlNodeKind.ProcessingInstruction;
        if (memo is not null && memo.TryGet(depth, parent, node, out var from, out var known))
        {
            if (from == node)
            {
                return known;
            }

            var continued = Count(from.NextSibling, node, hasName, known + 1, out var found);
            if (found)
            {
                memo.Set(depth, parent, node, continued);
                return continued;
            }
        }

        var count = Count(parent.FirstChild, node, hasName, 1, out _);
        memo?.Set(depth, parent, node, count);
        return count;
    }

    // Counts the siblings from start up to node that match its kind and name; found tells whether node was reached.
    private static int Count(XmlNode start, XmlNode node, bool hasName, int count, out bool found)
    {
        var sibling = start;
        for (; !sibling.IsEmpty && sibling != node; sibling = sibling.NextSibling)
        {
            if (sibling.Kind == node.Kind && (!hasName || SameName(sibling.Name, node.Name)))
            {
                count++;
            }
        }

        found = !sibling.IsEmpty;
        return count;
    }

    // The prefix does not take part: two prefixes of one namespace name the same element.
    private static bool SameName(XmlName left, XmlName right) =>
        left.Local == right.Local && left.NamespaceUri == right.NamespaceUri;
}
