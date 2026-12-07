#pragma warning disable CA1054, CA1056 // Approved shape (#406): namespace URIs are strings, like the XmlNameTable they are interned into.
namespace NetEvolve.Schemas.Xml.Model.Mutable;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>An element of an <see cref="XmlMutableDocument"/>.</summary>
/// <remarks>
/// A name is an expanded name: the namespace URI decides the identity of the name and the prefix is a hint for the serialized form.
/// Namespace declarations are not edited by hand; <see cref="XmlMutableDocument.Freeze"/> derives them. The type is not thread-safe.
/// </remarks>
public sealed class XmlMutableElement : XmlMutableNode
{
    private readonly List<XmlMutableAttribute> _attributes = [];

    internal XmlMutableElement(XmlMutableDocument document, string localName, string namespaceUri, string prefix)
        : base(document)
    {
        LocalName = localName;
        NamespaceUri = namespaceUri;
        Prefix = prefix;
    }

    /// <summary>Gets the local name.</summary>
    public string LocalName { get; }

    /// <summary>Gets the namespace URI; empty for no namespace.</summary>
    public string NamespaceUri { get; }

    /// <summary>Gets the prefix hint; empty for none.</summary>
    public string Prefix { get; }

    internal List<XmlMutableNode> Children { get; } = [];

    internal IReadOnlyList<XmlMutableAttribute> Attributes => _attributes;

    /// <summary>Appends a child element.</summary>
    /// <param name="localName">The local name, an NCName.</param>
    /// <param name="namespaceUri">The namespace URI, or <see langword="null"/> for none.</param>
    /// <param name="prefix">The prefix hint, or <see langword="null"/> for none; it needs a namespace URI.</param>
    /// <returns>The new element.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A name part is not valid, or <paramref name="prefix"/> has no namespace URI.</exception>
    /// <exception cref="XmlParseException">The element exceeds <see cref="XmlReaderLimits.MaxElementDepth"/> (<c>XML1102</c>).</exception>
    public XmlMutableElement AppendElement(string localName, string? namespaceUri = null, string? prefix = null)
    {
        var (ns, p) = XmlMutableNames.Validate(localName, namespaceUri, prefix);
        var depth = 2;
        for (var up = Parent; up is not null; up = up.Parent)
        {
            depth++;
        }

        if (depth > Document.Limits.MaxElementDepth)
        {
            throw new XmlParseException(new XmlDiagnostic(XmlErrorCodes.XML1102, default));
        }

        var child = new XmlMutableElement(Document, localName, ns, p) { Parent = this };
        Children.Add(child);
        return child;
    }

    /// <summary>Appends text; it merges into a preceding text node.</summary>
    /// <param name="text">The text; an empty string adds nothing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="text"/> has a character that XML does not allow.</exception>
    /// <exception cref="XmlParseException">The text node exceeds <see cref="XmlReaderLimits.MaxTextNodeLength"/> (<c>XML1107</c>).</exception>
    public void AppendText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        XmlMutableNames.ValidateChars(text);
        if (text.Length == 0)
        {
            return;
        }

        if (Children.Count > 0 && Children[Children.Count - 1] is XmlMutableLeaf { Kind: XmlLeafKind.Text } last)
        {
            CheckTextLength((long)last.Value.Length + text.Length);
            _ = last.Value.Append(text);
            return;
        }

        CheckTextLength(text.Length);
        Children.Add(new XmlMutableLeaf(Document, XmlLeafKind.Text, string.Empty, text) { Parent = this });
    }

    /// <summary>Sets an attribute: replaces the value of the attribute with this expanded name, or adds the attribute.</summary>
    /// <param name="localName">The local name, an NCName.</param>
    /// <param name="value">The value.</param>
    /// <param name="namespaceUri">The namespace URI, or <see langword="null"/> for none.</param>
    /// <param name="prefix">The prefix hint, or <see langword="null"/> for none; it needs a namespace URI.</param>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/> or <paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A name part or the value is not valid.</exception>
    /// <exception cref="XmlParseException">The element exceeds <see cref="XmlReaderLimits.MaxAttributesPerElement"/> (<c>XML1103</c>).</exception>
    public void SetAttribute(string localName, string value, string? namespaceUri = null, string? prefix = null)
    {
        var (ns, p) = XmlMutableNames.Validate(localName, namespaceUri, prefix);
        ArgumentNullException.ThrowIfNull(value);
        XmlMutableNames.ValidateChars(value);

        var index = IndexOfAttribute(localName, ns);
        if (index >= 0)
        {
            _attributes[index] = new XmlMutableAttribute(localName, ns, p, value);
            return;
        }

        if (_attributes.Count >= Document.Limits.MaxAttributesPerElement)
        {
            throw new XmlParseException(new XmlDiagnostic(XmlErrorCodes.XML1103, default));
        }

        _attributes.Add(new XmlMutableAttribute(localName, ns, p, value));
    }

    /// <summary>Gets the value of an attribute.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="namespaceUri">The namespace URI, or <see langword="null"/> for none.</param>
    /// <returns>The value, or <see langword="null"/> when the element has no such attribute.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/> is <see langword="null"/>.</exception>
    public string? GetAttribute(string localName, string? namespaceUri = null)
    {
        ArgumentNullException.ThrowIfNull(localName);
        var index = IndexOfAttribute(localName, namespaceUri ?? string.Empty);
        return index < 0 ? null : _attributes[index].Value;
    }

    /// <summary>Removes an attribute.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="namespaceUri">The namespace URI, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the attribute existed.</returns>
    /// <exception cref="ArgumentException"><paramref name="localName"/> is <see langword="null"/> or empty.</exception>
    public bool RemoveAttribute(string localName, string? namespaceUri = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(localName);
        var index = IndexOfAttribute(localName, namespaceUri ?? string.Empty);
        if (index < 0)
        {
            return false;
        }

        _attributes.RemoveAt(index);
        return true;
    }

    private int IndexOfAttribute(string localName, string namespaceUri)
    {
        for (var i = 0; i < _attributes.Count; i++)
        {
            var attribute = _attributes[i];
            if (
                string.Equals(attribute.LocalName, localName, StringComparison.Ordinal)
                && string.Equals(attribute.NamespaceUri, namespaceUri, StringComparison.Ordinal)
            )
            {
                return i;
            }
        }

        return -1;
    }

    private void CheckTextLength(long length)
    {
        if (length > Document.Limits.MaxTextNodeLength)
        {
            throw new XmlParseException(new XmlDiagnostic(XmlErrorCodes.XML1107, default));
        }
    }
}
