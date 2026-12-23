namespace NetEvolve.Schemas.Schematron.Xslt.Whitespace;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;

/// <summary>
/// Applies the whitespace declarations of a stylesheet to a source tree (XSLT 2.0 section 4.3): the tree is pumped through a filter into a
/// new tree on the same name table, and a whitespace-only text node is left out when the winning declaration for the name of its parent
/// is <c>xsl:strip-space</c> and no ancestor-or-self element has <c>xml:space="preserve"</c> without a closer <c>xml:space="default"</c>.
/// Whitespace is space, tab, carriage return, and line feed. Everything else, including the positions of the elements, is kept.
/// </summary>
/// <remarks>
/// Ownership: a tree owns managed arrays only and shares the name table, so the source tree needs no release once the copy exists; the copy
/// does not reference it.
/// Limitations: the copy holds no attribute type facts of a document type declaration and no unparsed entity or notation declarations,
/// and a text node that consists of several text events is judged as a whole, so CDATA sections and references count as text.
/// </remarks>
internal static class XsltWhitespaceStripper
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>Strips a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="table">The declarations.</param>
    /// <returns>The tree without the stripped text nodes; <paramref name="tree"/> itself when the table strips nothing.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    internal static XmlDocumentTree Strip(XmlDocumentTree tree, XsltWhitespaceTable table)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(table);

        if (!table.HasStrip)
        {
            return tree;
        }

        using var builder = new XmlTreeBuilder(tree.Names, tree.Document.DocumentUriString);
        var sink = new StripSink(builder, table);
        XmlTreePump.Pump(tree.Document, sink);
        return builder.Complete();
    }

    private sealed class StripSink(XmlTreeBuilder inner, XsltWhitespaceTable table) : IXmlSink
    {
        private readonly Dictionary<(XmlSymbol Namespace, XmlSymbol Local), bool> _matched = [];
        private readonly List<(bool Matched, bool Preserve)> _open = [];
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
            var key = (name.NamespaceUri, name.Local);
            if (!_matched.TryGetValue(key, out var matched))
            {
                var names = inner.Names;
                var namespaceName = name.NamespaceUri.IsEmpty ? string.Empty : names.GetString(name.NamespaceUri);
                matched = table.Strips(namespaceName, names.GetString(name.Local));
                _matched.Add(key, matched);
            }

            // xml:space is inherited; the attribute of this element, if any, arrives before the first child.
            var preserve = _open.Count > 0 && _open[_open.Count - 1].Preserve;
            _open.Add((matched, preserve));
            inner.StartElement(name, position);
        }

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => inner.NamespaceDeclaration(prefix, uri);

        public void Attribute(XmlName name, ReadOnlySpan<char> value)
        {
            if (!name.NamespaceUri.IsEmpty && IsXmlSpace(name))
            {
                if (value.SequenceEqual("preserve".AsSpan()))
                {
                    _open[_open.Count - 1] = (_open[_open.Count - 1].Matched, true);
                }
                else if (value.SequenceEqual("default".AsSpan()))
                {
                    _open[_open.Count - 1] = (_open[_open.Count - 1].Matched, false);
                }
            }

            inner.Attribute(name, value);
        }

        public void EndAttributes() => inner.EndAttributes();

        public void EndElement(XmlName name)
        {
            Flush();
            _open.RemoveAt(_open.Count - 1);
            inner.EndElement(name);
        }

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
        {
            if (!_inText)
            {
                _inText = true;
                _passing = _open.Count == 0 || !_open[_open.Count - 1].Matched || _open[_open.Count - 1].Preserve;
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
