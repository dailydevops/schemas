namespace NetEvolve.Schemas.Schematron.Expansion.AbstractPatterns;

using System;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Copies the XSLT element that the parser kept for a property into a tree of its own with the parameters of one instance substituted
/// in every attribute value (#1595), so the expressions of the instruction read the values of that instance. Text content is not
/// substituted, because an XSLT instruction reads expressions from attributes only.
/// </summary>
internal static class XsltContentSubstitution
{
    /// <summary>Gets the content itself when no attribute value of the element subtree changes, otherwise a copy over a new tree.</summary>
    internal static SchematronXsltContent Apply(SubstitutionTable table, SchematronXsltContent content)
    {
        var element = content.Element.Node;
        using var builder = new XmlTreeBuilder(null, element.DocumentUriString);
        var sink = new SubstitutingSink(table, builder);
        XmlTreePump.Pump(element, sink);
        return sink.Changed
            ? new SchematronXsltContent(content.Location, new XPathNode(builder.Complete().Document))
            : content;
    }

    internal sealed class SubstitutingSink(SubstitutionTable table, XmlTreeBuilder inner) : IXmlSink
    {
        internal bool Changed { get; private set; }

        public XmlNameTable Names => inner.Names;

        public void StartDocument(in XmlDeclaration declaration) => inner.StartDocument(declaration);

        public void EndDocument() => inner.EndDocument();

        public void StartElement(XmlName name, XmlPosition position) => inner.StartElement(name, position);

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => inner.NamespaceDeclaration(prefix, uri);

        public void Attribute(XmlName name, ReadOnlySpan<char> value)
        {
            if (value.IndexOf('$') < 0)
            {
                inner.Attribute(name, value);
                return;
            }

            var text = value.ToString();
            var applied = table.Apply(text);
            Changed |= !ReferenceEquals(applied, text);
            inner.Attribute(name, applied.AsSpan());
        }

        public void EndAttributes() => inner.EndAttributes();

        public void EndElement(XmlName name) => inner.EndElement(name);

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => inner.Text(text, kind);

        public void Comment(ReadOnlySpan<char> text) => inner.Comment(text);

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
            inner.ProcessingInstruction(target, data);

        public void Doctype(in XmlDoctypeInfo doctype) => inner.Doctype(doctype);
    }
}
