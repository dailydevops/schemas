#pragma warning disable CA1054 // Approved shape (#406): namespace URIs are strings, like the XmlNameTable they are interned into.

namespace NetEvolve.Schemas.Xml.Writer;

using System;
using NetEvolve.Schemas.Xml.Contracts;

public sealed partial class XmlWriter
{
    /// <summary>Starts an element without a namespace; the name is interned into <see cref="Names"/>.</summary>
    /// <param name="localName">The local name.</param>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The name table is frozen and lacks a name, or is full.</exception>
    public void StartElement(string localName)
    {
        ArgumentNullException.ThrowIfNull(localName);
        StartElement(_names.Intern("".AsSpan(), localName.AsSpan(), "".AsSpan()), default);
    }

    /// <summary>Starts an element in a namespace; the names are interned into <see cref="Names"/>.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="namespaceUri">The namespace URI, empty for none.</param>
    /// <param name="prefix">The preferred prefix, empty for the default namespace.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The name table is frozen and lacks a name, or is full.</exception>
    public void StartElement(string localName, string namespaceUri, string prefix = "")
    {
        ArgumentNullException.ThrowIfNull(localName);
        ArgumentNullException.ThrowIfNull(namespaceUri);
        ArgumentNullException.ThrowIfNull(prefix);
        StartElement(_names.Intern(prefix.AsSpan(), localName.AsSpan(), namespaceUri.AsSpan()), default);
    }

    /// <summary>Ends the innermost open element.</summary>
    /// <exception cref="XmlWriteException">No element is open.</exception>
    /// <exception cref="InvalidOperationException">The start tag of the element has not been ended with <see cref="EndAttributes"/>.</exception>
    public void EndElement()
    {
        NotInTag();
        if (_depth == 0)
        {
            throw Error(XmlErrorCodes.XML0005);
        }

        EndElement(_open[_depth - 1].Name);
    }

    /// <summary>Declares a namespace on the current start tag; the strings are interned into <see cref="Names"/>.</summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="uri">The namespace URI.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The name table is frozen and lacks a string, or is full.</exception>
    public void NamespaceDeclaration(string prefix, string uri)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(uri);
        NamespaceDeclaration(_names.Intern(prefix.AsSpan()), _names.Intern(uri.AsSpan()));
    }

    /// <summary>Adds an attribute without a namespace to the current start tag.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The name table is frozen and lacks a name, or is full.</exception>
    public void Attribute(string localName, string value)
    {
        ArgumentNullException.ThrowIfNull(localName);
        ArgumentNullException.ThrowIfNull(value);
        Attribute(_names.Intern("".AsSpan(), localName.AsSpan(), "".AsSpan()), value.AsSpan());
    }

    /// <summary>Adds an attribute in a namespace to the current start tag.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="namespaceUri">The namespace URI, empty for none.</param>
    /// <param name="prefix">The preferred prefix.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The name table is frozen and lacks a name, or is full.</exception>
    public void Attribute(string localName, string namespaceUri, string prefix, string value)
    {
        ArgumentNullException.ThrowIfNull(localName);
        ArgumentNullException.ThrowIfNull(namespaceUri);
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(value);
        Attribute(_names.Intern(prefix.AsSpan(), localName.AsSpan(), namespaceUri.AsSpan()), value.AsSpan());
    }

    /// <summary>Writes a processing instruction; the target is interned into <see cref="Names"/>.</summary>
    /// <param name="target">The target.</param>
    /// <param name="data">The data.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The name table is frozen and lacks the target, or is full.</exception>
    public void ProcessingInstruction(string target, string data)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(data);
        ProcessingInstruction(_names.Intern(target.AsSpan()), data.AsSpan());
    }

    /// <summary>Writes character data.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public void Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text(text.AsSpan(), XmlTextKind.Text);
    }
}
