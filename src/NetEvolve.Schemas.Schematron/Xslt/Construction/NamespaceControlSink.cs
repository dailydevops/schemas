namespace NetEvolve.Schemas.Schematron.Xslt.Construction;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Model;

/// <summary>
/// Forwards the events of an Xml pump to a tree sink and applies the namespace controls of XSLT 2.0 section 5.7.1 and
/// <c>copy-namespaces</c> of sections 11.9.1 and 11.9.2. With <c>inheritRoot</c> set to <see langword="false"/> the top-level
/// elements of the pumped nodes do not take over the namespace nodes of the element they are added to. With
/// <c>copyNamespaces</c> set to <see langword="false"/> no element keeps the namespace nodes of its source: the namespace
/// declarations of the source are dropped and only the declarations that the names of the element and its attributes need are
/// written (the namespace fixup of section 5.7.3); the descendants inherit from their copied ancestors as usual.
/// </summary>
/// <remarks>
/// The switch for the namespace nodes of an element is a feature of the Xml tree builder, so a target of another kind ignores
/// <c>inheritRoot</c>. Not thread-safe; one instance per pump.
/// </remarks>
internal sealed class NamespaceControlSink : IXmlSink
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private readonly IXmlSink _target;
    private readonly bool _inheritRoot;
    private readonly bool _copyNamespaces;
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _scope = [];
    private readonly List<int> _marks = [];
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _declarations = [];
    private readonly List<(XmlName Name, string Value)> _attributes = [];
    private XmlName _name;
    private XmlPosition _position;
    private bool _root;

    internal NamespaceControlSink(IXmlSink target, bool inheritRoot, bool copyNamespaces)
    {
        ArgumentNullException.ThrowIfNull(target);

        _target = target;
        _inheritRoot = inheritRoot;
        _copyNamespaces = copyNamespaces;
    }

    /// <inheritdoc />
    public XmlNameTable Names => _target.Names;

    /// <summary>Starts an element in a target and chooses whether it inherits the namespace nodes of its parent.</summary>
    /// <param name="target">The target.</param>
    /// <param name="name">The name of the element.</param>
    /// <param name="position">The position of the element.</param>
    /// <param name="inherit"><see langword="false"/> to give the element the declared namespaces only.</param>
    internal static void Start(IXmlSink target, XmlName name, XmlPosition position, bool inherit)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!inherit && target is XmlTreeBuilder builder)
        {
            builder.StartElement(name, position, false);
        }
        else
        {
            target.StartElement(name, position);
        }
    }

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) => _target.StartDocument(in declaration);

    /// <inheritdoc />
    public void EndDocument() => _target.EndDocument();

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position)
    {
        _marks.Add(_scope.Count);
        _root = _marks.Count == 1;
        if (_copyNamespaces)
        {
            Start(_target, name, position, !_root || _inheritRoot);
            if (_root && _inheritRoot && name.NamespaceUri.IsEmpty)
            {
                // The copy of an element in no namespace must not take over a default namespace of its new parent.
                _target.NamespaceDeclaration(default, default);
            }

            return;
        }

        _name = name;
        _position = position;
        _declarations.Clear();
        _attributes.Clear();
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        if (_copyNamespaces)
        {
            _target.NamespaceDeclaration(prefix, uri);
        }
    }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        if (_copyNamespaces)
        {
            _target.Attribute(name, value);
        }
        else
        {
            _attributes.Add((name, value.ToString()));
        }
    }

    /// <inheritdoc />
    public void EndAttributes()
    {
        if (_copyNamespaces)
        {
            _target.EndAttributes();
            return;
        }

        Fixup(_name.Prefix, _name.NamespaceUri, true);
        foreach (var (name, _) in _attributes)
        {
            Fixup(name.Prefix, name.NamespaceUri, false);
        }

        Start(_target, _name, _position, !_root || _inheritRoot);
        foreach (var (prefix, uri) in _declarations)
        {
            _target.NamespaceDeclaration(prefix, uri);
        }

        foreach (var (name, value) in _attributes)
        {
            _target.Attribute(name, value.AsSpan());
        }

        _target.EndAttributes();
    }

    /// <inheritdoc />
    public void EndElement(XmlName name)
    {
        _target.EndElement(name);
        var mark = _marks[_marks.Count - 1];
        _marks.RemoveAt(_marks.Count - 1);
        if (_scope.Count > mark)
        {
            _scope.RemoveRange(mark, _scope.Count - mark);
        }
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => _target.Text(text, kind);

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => _target.Comment(text);

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        _target.ProcessingInstruction(target, data);

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => _target.Doctype(in doctype);

    // Declares the namespace of a name when no binding of its prefix to it is in scope; an element in no namespace undeclares a
    // default namespace that is in scope. A root that inherits from its target cannot see the default namespace of the target here,
    // so it always undeclares (no namespace node is created when there is nothing to undeclare).
    private void Fixup(XmlSymbol prefix, XmlSymbol uri, bool isElement)
    {
        if (uri.IsEmpty)
        {
            if (isElement && (!Lookup(default).IsEmpty || (_root && _inheritRoot)))
            {
                Declare(default, default);
            }

            return;
        }

        if (string.Equals(_target.Names.GetString(uri), XmlNamespace, StringComparison.Ordinal))
        {
            return;
        }

        if (Lookup(prefix) != uri)
        {
            Declare(prefix, uri);
        }
    }

    private void Declare(XmlSymbol prefix, XmlSymbol uri)
    {
        _declarations.Add((prefix, uri));
        _scope.Add((prefix, uri));
    }

    private XmlSymbol Lookup(XmlSymbol prefix)
    {
        for (var i = _scope.Count - 1; i >= 0; i--)
        {
            if (_scope[i].Prefix == prefix)
            {
                return _scope[i].Uri;
            }
        }

        return default;
    }
}
