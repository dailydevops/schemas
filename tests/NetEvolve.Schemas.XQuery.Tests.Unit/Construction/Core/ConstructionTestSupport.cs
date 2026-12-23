namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XQuery.Construction.Core;

internal static class ConstructionTestSupport
{
    internal static XQueryConstructionSink NewSink(
        bool preserve = true,
        bool inherit = true,
        int maxNodeCount = int.MaxValue
    ) =>
        new(
            new SpanInterningNameTable(100_000),
            new XQueryConstructionOptions(preserve, inherit),
            maxNodeCount: maxNodeCount
        );

    internal static XmlName N(this XQueryConstructionSink sink, string local, string prefix = "", string uri = "") =>
        sink.Names.Intern(prefix, local, uri);

    // Builds <r xmlns:p="urn:p" xmlns:q="urn:q"><p:c p:a="1">t</p:c></r> as a stand-alone tree (the node to copy is p:c or r).
    internal static XmlNode SourceTree()
    {
        using var b = new XmlTreeBuilder(new SpanInterningNameTable(100_000));
        var r = b.Names.Intern("", "r", "");
        var c = b.Names.Intern("p", "c", "urn:p");
        var a = b.Names.Intern("p", "a", "urn:p");
        b.StartDocument(default);
        b.StartElement(r, default);
        b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
        b.NamespaceDeclaration(b.Names.Intern("q"), b.Names.Intern("urn:q"));
        b.EndAttributes();
        b.StartElement(c, default);
        b.Attribute(a, "1".AsSpan());
        b.EndAttributes();
        b.Text("t".AsSpan(), XmlTextKind.Text);
        b.EndElement(c);
        b.EndElement(r);
        b.EndDocument();
        return new XmlNode(b.Complete(), 0);
    }

    internal static XmlNode Child(this XmlNode node, int position)
    {
        var child = node.FirstChild;
        for (var i = 0; i < position; i++)
        {
            child = child.NextSibling;
        }

        return child;
    }

    // The in-scope namespace nodes of an element as sorted "prefix=uri" strings.
    internal static string[] InScope(this XmlNode element)
    {
        var list = new List<string>();
        for (var ns = element.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            list.Add(element.Tree!.Names.GetString(ns.Name.Local) + "=" + ns.StringValue);
        }

        list.Sort(StringComparer.Ordinal);
        return [.. list];
    }

    // Compact form: elements with qualified names and attributes, text as is, comments and PIs in markup.
    internal static string Dump(this XmlNode node)
    {
        var sb = new StringBuilder();
        Write(node, sb);
        return sb.ToString();
    }

    private static void Write(XmlNode node, StringBuilder sb)
    {
        var names = node.Tree!.Names;
        switch (node.Kind)
        {
            case XmlNodeKind.Document:
                for (var c = node.FirstChild; !c.IsEmpty; c = c.NextSibling)
                {
                    Write(c, sb);
                }

                break;
            case XmlNodeKind.Element:
                var qn = Qualified(node, names);
                sb.Append('<').Append(qn);
                for (var at = node.FirstAttribute; !at.IsEmpty; at = at.NextAttribute)
                {
                    sb.Append(' ').Append(Qualified(at, names)).Append("=\"").Append(at.StringValue).Append('"');
                }

                sb.Append('>');
                for (var c = node.FirstChild; !c.IsEmpty; c = c.NextSibling)
                {
                    Write(c, sb);
                }

                sb.Append("</").Append(qn).Append('>');
                break;
            case XmlNodeKind.Text:
                sb.Append('[').Append(node.StringValue).Append(']');
                break;
            case XmlNodeKind.Comment:
                sb.Append("<!--").Append(node.StringValue).Append("-->");
                break;
            case XmlNodeKind.ProcessingInstruction:
                sb.Append("<?")
                    .Append(names.GetString(node.Name.Local))
                    .Append(' ')
                    .Append(node.StringValue)
                    .Append("?>");
                break;
        }
    }

    private static string Qualified(XmlNode node, XmlNameTable names)
    {
        var name = node.Name;
        var local = names.GetString(name.Local);
        return name.Prefix.IsEmpty ? local : names.GetString(name.Prefix) + ":" + local;
    }
}
