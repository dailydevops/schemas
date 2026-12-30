namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;

/// <summary>
/// The <c>strip-space="all"</c> option of a document load: the tree is rebuilt without its whitespace-only text nodes, except the
/// ones within the scope of <c>xml:space="preserve"</c> (<c>fn:doc</c>, XPath 4.0). The rules of a host, such as the declarations of
/// <c>xsl:strip-space</c>, do not take part.
/// </summary>
internal static class DocumentWhitespace
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>Rebuilds a tree without the whitespace-only text nodes that are not preserved.</summary>
    /// <param name="tree">The tree.</param>
    /// <returns>The stripped tree.</returns>
    internal static XmlDocumentTree StripAll(XmlDocumentTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var documentUri = tree.Document.DocumentUriString;

        // A tree without a document URI (fn:parse-xml) keeps the base URI that it was given.
        using var builder = new XmlTreeBuilder(tree.Names, documentUri)
        {
            BaseUriString = documentUri is null ? tree.Document.BaseUriString : null,
        };
        var sink = new StripSink(builder);
        XmlTreePump.Pump(tree.Document, sink);
        return builder.Complete();
    }

    private sealed class StripSink(XmlTreeBuilder inner) : IXmlSink
    {
        private readonly List<bool> _preserve = [];
        private char[] _pending = new char[64];
        private int _pendingLength;
        private XmlTextKind _pendingKind;
        private bool _inText;
        private bool _passing;

        public XmlNameTable Names => inner.Names;

        public void StartDocument(in XmlDeclaration declaration) => inner.StartDocument(in declaration);

        public void EndDocument()
        {
            Flush();
            inner.EndDocument();
        }

        public void StartElement(XmlName name, XmlPosition position)
        {
            Flush();

            // xml:space is inherited; the attribute of this element, if any, arrives before the first child.
            _preserve.Add(_preserve.Count > 0 && _preserve[_preserve.Count - 1]);
            inner.StartElement(name, position);
        }

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => inner.NamespaceDeclaration(prefix, uri);

        public void Attribute(XmlName name, ReadOnlySpan<char> value)
        {
            if (!name.NamespaceUri.IsEmpty && IsXmlSpace(name))
            {
                if (value.SequenceEqual("preserve".AsSpan()))
                {
                    _preserve[_preserve.Count - 1] = true;
                }
                else if (value.SequenceEqual("default".AsSpan()))
                {
                    _preserve[_preserve.Count - 1] = false;
                }
            }

            inner.Attribute(name, value);
        }

        public void EndAttributes() => inner.EndAttributes();

        public void EndElement(XmlName name)
        {
            Flush();
            _preserve.RemoveAt(_preserve.Count - 1);
            inner.EndElement(name);
        }

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
        {
            if (!_inText)
            {
                _inText = true;
                _passing = _preserve.Count > 0 && _preserve[_preserve.Count - 1];
                _pendingLength = 0;
                _pendingKind = kind;
            }

            if (_passing)
            {
                inner.Text(text, kind);
                return;
            }

            if (!IsWhitespace(text))
            {
                // The node has text: it stays, with the whitespace that came before.
                _passing = true;
                inner.Text(_pending.AsSpan(0, _pendingLength), _pendingKind);
                inner.Text(text, kind);
                return;
            }

            if (_pendingLength + text.Length > _pending.Length)
            {
                Array.Resize(ref _pending, Math.Max(_pending.Length * 2, _pendingLength + text.Length));
            }

            text.CopyTo(_pending.AsSpan(_pendingLength));
            _pendingLength += text.Length;
        }

        public void Comment(ReadOnlySpan<char> text)
        {
            Flush();
            inner.Comment(text);
        }

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
        {
            Flush();
            inner.ProcessingInstruction(target, data);
        }

        public void Doctype(in XmlDoctypeInfo doctype) => inner.Doctype(in doctype);

        // A text node ends at the next event that is not text; a node that held only whitespace and is not passing is dropped here.
        private void Flush()
        {
            _inText = false;
            _passing = false;
            _pendingLength = 0;
        }

        private bool IsXmlSpace(XmlName name) =>
            string.Equals(inner.Names.GetString(name.Local), "space", StringComparison.Ordinal)
            && string.Equals(inner.Names.GetString(name.NamespaceUri), XmlNamespace, StringComparison.Ordinal);

        private static bool IsWhitespace(ReadOnlySpan<char> text)
        {
            foreach (var c in text)
            {
                if (c is not (' ' or '\t' or '\n' or '\r'))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
