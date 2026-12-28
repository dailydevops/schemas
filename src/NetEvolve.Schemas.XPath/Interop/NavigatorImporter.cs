namespace NetEvolve.Schemas.XPath.Interop;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Xml.XPath;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Interop;
using XmlNode = NetEvolve.Schemas.Xml.Contracts.XmlNode;

/// <summary>Copies the subtree under an <see cref="XPathNavigator"/> into the document model.</summary>
/// <remarks>The walk is iterative, so the depth of the source cannot overflow the stack.</remarks>
internal sealed class NavigatorImporter
{
    private const string XmlUri = "http://www.w3.org/XML/1998/namespace";

    private readonly XPathNavigatorImportOptions _options;
    private readonly CancellationToken _cancellationToken;

    // The bindings in scope of the snapshot, innermost last; _marks holds the count before each open element.
    // ponytail: lookups scan the list, O(declarations in scope) per element; a per-prefix stack if a source ever declares hundreds.
    private readonly List<(string Prefix, string Uri)> _scope = [];
    private readonly Stack<int> _marks = new();
    private readonly List<(
        string Prefix,
        string Local,
        string Uri,
        string Value,
        XPathNavigator? Source
    )> _attributes = [];

    // The source navigators in the document order of the snapshot; null for the document node of a subtree.
    private readonly List<XPathNavigator?>? _sources;
    private bool _inText;
    private int _nodes;

    private NavigatorImporter(XPathNavigatorImportOptions options, CancellationToken cancellationToken)
    {
        _options = options;
        _cancellationToken = cancellationToken;
        _sources = options.KeepSourceMap ? [] : null;
    }

    internal static XPathNavigatorImport Import(
        XPathNavigator source,
        XPathNavigatorImportOptions options,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cursor = source.Clone();
        var type = cursor.NodeType;
        // Root and Element are the first two members of the enumeration.
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)type, (int)XPathNodeType.Element, nameof(source));

        var importer = new NavigatorImporter(options, cancellationToken);
        return importer.Run(cursor, type == XPathNodeType.Root);
    }

    private XPathNavigatorImport Run(XPathNavigator cursor, bool isRoot)
    {
        var baseUri = cursor.BaseURI;
        using var emitter = new TreeEmitter(null, string.IsNullOrEmpty(baseUri) ? null : baseUri);
        emitter.StartDocument(null, null, null);
        Count();
        _sources?.Add(isRoot ? cursor.Clone() : null);

        if (!isRoot || cursor.MoveToFirstChild())
        {
            Walk(cursor, isRoot, emitter);
        }

        var tree = emitter.Complete();
        return new XPathNavigatorImport(tree, _sources is null ? null : Map(tree, _sources));
    }

    private void Walk(XPathNavigator cursor, bool isRoot, TreeEmitter emitter)
    {
        var depth = 0;
        while (true)
        {
            if (cursor.NodeType == XPathNodeType.Element)
            {
                StartElement(cursor, ++depth, emitter);
                if (cursor.MoveToFirstChild())
                {
                    continue;
                }

                EndElement(cursor, emitter);
                depth--;
            }
            else
            {
                Leaf(cursor, depth, emitter);
            }

            while (true)
            {
                // The siblings of the element of a subtree import are not part of it.
                if (depth == 0 && !isRoot)
                {
                    return;
                }

                if (cursor.MoveToNext())
                {
                    break;
                }

                if (depth == 0 || !cursor.MoveToParent())
                {
                    return;
                }

                EndElement(cursor, emitter);
                depth--;
            }
        }
    }

    private void StartElement(XPathNavigator cursor, int depth, TreeEmitter emitter)
    {
        if (depth > _options.Limits.MaxDepth)
        {
            throw Limit(XmlErrorCodes.XML1102);
        }

        Count();
        _inText = false;
        _sources?.Add(cursor.Clone());
        var prefix = cursor.Prefix;
        var uri = cursor.NamespaceURI;
        emitter.StartElement(prefix, cursor.LocalName, uri, default);
        _marks.Push(_scope.Count);

        // The snapshot root takes every binding in scope, so a subtree keeps what it inherited; a descendant takes its own.
        var scope = depth == 1 ? XPathNamespaceScope.ExcludeXml : XPathNamespaceScope.Local;
        var namespaces = cursor.Clone();
        if (namespaces.MoveToFirstNamespace(scope))
        {
            do
            {
                var name = namespaces.LocalName;
                var value = namespaces.Value;
                if (
                    !string.Equals(name, "xml", StringComparison.Ordinal)
                    && (value.Length != 0 || Lookup(name) is { Length: > 0 })
                )
                {
                    Declare(name, value, emitter);
                }
            } while (namespaces.MoveToNextNamespace(scope));
        }

        // A navigator need not report the declaration a name uses (a tree built in code), nor an undeclaration of the default.
        if (!string.Equals(Lookup(prefix) ?? string.Empty, uri, StringComparison.Ordinal))
        {
            Declare(prefix, uri, emitter);
        }

        if (
            prefix.Length != 0
            && Lookup(string.Empty) is { Length: > 0 }
            && cursor.GetNamespace(string.Empty).Length == 0
        )
        {
            Declare(string.Empty, string.Empty, emitter);
        }

        Attributes(cursor, emitter);
        emitter.EndAttributes();
    }

    private void Attributes(XPathNavigator cursor, TreeEmitter emitter)
    {
        var attribute = cursor.Clone();
        if (!attribute.MoveToFirstAttribute())
        {
            return;
        }

        _attributes.Clear();
        do
        {
            Count();
            var uri = attribute.NamespaceURI;
            var prefix = uri.Length == 0 ? string.Empty : AttributePrefix(attribute.Prefix, uri, emitter);
            _attributes.Add(
                (prefix, attribute.LocalName, uri, attribute.Value, _sources is null ? null : attribute.Clone())
            );
        } while (attribute.MoveToNextAttribute());

        // Every namespace declaration comes before the first attribute.
        foreach (var (prefix, local, uri, value, source) in _attributes)
        {
            emitter.Attribute(prefix, local, uri, value);
            _sources?.Add(source);
        }
    }

    // An attribute in a namespace needs a non-empty prefix that is bound to it.
    private string AttributePrefix(string prefix, string uri, TreeEmitter emitter)
    {
        if (string.Equals(uri, XmlUri, StringComparison.Ordinal))
        {
            return "xml";
        }

        if (prefix.Length != 0)
        {
            if (!string.Equals(Lookup(prefix), uri, StringComparison.Ordinal))
            {
                Declare(prefix, uri, emitter);
            }

            return prefix;
        }

        for (var i = _scope.Count - 1; i >= 0; i--)
        {
            var (name, value) = _scope[i];
            if (
                name.Length != 0
                && string.Equals(value, uri, StringComparison.Ordinal)
                && string.Equals(Lookup(name), uri, StringComparison.Ordinal)
            )
            {
                return name;
            }
        }

        var number = 1;
        string generated;
        do
        {
            generated = "p" + number++.ToString(CultureInfo.InvariantCulture);
        } while (Lookup(generated) is not null);

        Declare(generated, uri, emitter);
        return generated;
    }

    private void Declare(string prefix, string uri, TreeEmitter emitter)
    {
        // One declaration per prefix and element.
        for (var i = _marks.Peek(); i < _scope.Count; i++)
        {
            if (string.Equals(_scope[i].Prefix, prefix, StringComparison.Ordinal))
            {
                return;
            }
        }

        Count();
        _scope.Add((prefix, uri));
        emitter.NamespaceDeclaration(prefix, uri);
    }

    private string? Lookup(string prefix)
    {
        for (var i = _scope.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_scope[i].Prefix, prefix, StringComparison.Ordinal))
            {
                return _scope[i].Uri;
            }
        }

        return null;
    }

    private void EndElement(XPathNavigator cursor, TreeEmitter emitter)
    {
        _inText = false;
        var mark = _marks.Pop();
        _scope.RemoveRange(mark, _scope.Count - mark);
        emitter.EndElement(cursor.Prefix, cursor.LocalName, cursor.NamespaceURI);
    }

    private void Leaf(XPathNavigator cursor, int depth, TreeEmitter emitter)
    {
        Count();
        switch (cursor.NodeType)
        {
            case XPathNodeType.Text or XPathNodeType.Whitespace or XPathNodeType.SignificantWhitespace:
                var text = cursor.Value;

                // The data model has no text outside the document element, and no empty text; adjacent text is one node.
                if (depth == 0 || text.Length == 0)
                {
                    return;
                }

                if (!_inText)
                {
                    _sources?.Add(cursor.Clone());
                    _inText = true;
                }

                emitter.Text(text, XmlTextKind.Text);
                return;
            case XPathNodeType.Comment:
                emitter.Comment(cursor.Value);
                break;
            case XPathNodeType.ProcessingInstruction:
                emitter.ProcessingInstruction(cursor.LocalName, cursor.Value);
                break;
            default:
                return;
        }

        _inText = false;
        _sources?.Add(cursor.Clone());
    }

    private void Count()
    {
        if (++_nodes > _options.MaxNodes)
        {
            throw Limit(XmlErrorCodes.XML1108);
        }

        if ((_nodes & 1023) == 0)
        {
            _cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private static XmlParseException Limit(XmlErrorCode code) => new(new XmlDiagnostic(code, default));

    // The importer recorded the sources in the document order of the tree: node, attributes, children.
    private static Dictionary<XmlNode, XPathNavigator> Map(XmlTree tree, List<XPathNavigator?> sources)
    {
        var map = new Dictionary<XmlNode, XPathNavigator>(sources.Count);
        var next = 0;
        var node = tree.Document;
        while (true)
        {
            Add(node);
            if (node.Kind == XmlNodeKind.Element)
            {
                for (var a = node.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
                {
                    Add(a);
                }
            }

            if (!node.FirstChild.IsEmpty)
            {
                node = node.FirstChild;
                continue;
            }

            while (node.NextSibling.IsEmpty)
            {
                node = node.Parent;
                if (node.IsEmpty || node.Kind == XmlNodeKind.Document)
                {
                    return map;
                }
            }

            node = node.NextSibling;
        }

        void Add(XmlNode added)
        {
            if (sources[next++] is { } source)
            {
                map.Add(added, source);
            }
        }
    }
}
