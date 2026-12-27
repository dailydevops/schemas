namespace NetEvolve.Schemas.XPath.Interop;

using System;
using System.Globalization;
using System.Xml;
using System.Xml.Schema;
using System.Xml.XPath;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using XmlNameTable = System.Xml.XmlNameTable;
using XmlNode = NetEvolve.Schemas.Xml.Contracts.XmlNode;

/// <summary>A read-only <see cref="XPathNavigator"/> that is a view over an <see cref="XmlTree"/>: a cursor of a tree and an index, with no copy.</summary>
/// <remarks>
/// <para>Create one with <see cref="XPathNavigatorInterop.CreateNavigator(XmlTree, XPathNavigatorOptions)"/> or <see cref="XPathNavigatorInterop.CreateNavigator(XPathNode, XPathNavigatorOptions)"/>. The tree is immutable and thread safe; a navigator is not, as for every navigator.</para>
/// <para>Mapping of the data model: a document node is <see cref="XPathNodeType.Root"/>; element, attribute, text, comment, and processing instruction nodes map to their kinds; namespace nodes map to <see cref="XPathNodeType.Namespace"/> with the prefix as local name and the URI as value. Namespace declarations are never attributes.</para>
/// <list type="bullet">
/// <item><description>Whitespace-only text is <see cref="XPathNodeType.Text"/>: the model keeps no whitespace kinds, and the base class library refuses <c>xsl:strip-space</c> for every loaded navigator, so the kinds change nothing for XSLT.</description></item>
/// <item><description><see cref="IsEmptyElement"/> is always <see langword="false"/>: the model keeps no distinction between <c>&lt;a/&gt;</c> and <c>&lt;a&gt;&lt;/a&gt;</c>.</description></item>
/// <item><description><see cref="BaseURI"/> is the base URI of the document node for every position, as the base class library navigators report it: <c>xml:base</c> is not applied. It is the empty string when there is none. The data model base URI of a node, which honors <c>xml:base</c>, is <c>Node.Node.BaseUri</c>.</description></item>
/// <item><description>The <c>xml</c> namespace node is synthesized after the declared ones for <see cref="XPathNamespaceScope.All"/> only. An undeclaration (<c>xmlns=""</c>) is not a namespace node, as the data model has none for the empty URI. The order of namespace nodes is the order of the tree. A namespace node is a position of its element: the same declaration seen from two elements is two positions, and <see cref="XPathNavigator.MoveToParent"/> returns to the element it came from.</description></item>
/// <item><description>Document order is the order of the data model: an element, its namespace nodes, its attributes, then its children. Nodes of two trees compare as <see cref="XmlNodeOrder.Unknown"/>, and <see cref="MoveTo"/> refuses a navigator of another tree.</description></item>
/// <item><description><see cref="XPathNavigator.MoveToPrevious"/> scans the siblings from the first child: the tree has no previous-sibling link.</description></item>
/// <item><description>Types: without a typed document (<see cref="XPathNavigatorOptions.TypedDocument"/>) every node is untyped: <see cref="XPathNavigator.SchemaInfo"/> is <see langword="null"/> and values are strings. With one, an annotated element or attribute reports its type and typed value; see the remarks on <see cref="SchemaInfo"/> and <see cref="TypedValue"/> for what is mapped and what is lost.</description></item>
/// </list>
/// <para>
/// Limits: <see cref="XPathNavigator.Select(string)"/>, <see cref="XPathNavigator.Evaluate(string)"/>, <see cref="XPathNavigator.Matches(string)"/>, and XSLT run the base class library's XPath 1.0 engine over the navigator. That engine is not the engine of this library: none of
/// its limits, work budget, cancellation, or resource resolver policy applies, and a feature of a later XPath version (<see langword="for"/>, <see langword="if"/>, maps, arrays) fails with the
/// <see cref="XPathException"/> of the base class library. The navigator itself performs no I/O. To use this library's engine, compile an expression and evaluate it over <see cref="Node"/>.
/// </para>
/// </remarks>
public sealed class XPathTreeNavigator : XPathNavigator
{
    private const string XmlPrefix = "xml";
    private const string XmlNamespaceUri = "http://www.w3.org/XML/1998/namespace";

    private readonly NavigatorNames _names;
    private readonly IXPathTypedDocument? _typed;
    private XmlNode _node;
    private int _owner;
    private Position _position;
    private CachedName? _cache;

    private enum Position : byte
    {
        // The cursor is on the node itself.
        Node,

        // The cursor is on a namespace row, seen from the element at _owner.
        Namespace,

        // The cursor is on the synthesized xml namespace node of the element _node.
        XmlNamespace,
    }

    private XPathTreeNavigator(
        NavigatorNames names,
        IXPathTypedDocument? typed,
        XmlNode node,
        int owner,
        Position position
    )
    {
        _names = names;
        _typed = typed;
        _node = node;
        _owner = owner;
        _position = position;
    }

    private XPathTreeNavigator(XPathTreeNavigator source)
        : this(source._names, source._typed, source._node, source._owner, source._position) => _cache = source._cache;

    /// <summary>Gets the node of the data model under the cursor.</summary>
    /// <exception cref="InvalidOperationException">The cursor is on the synthesized <c>xml</c> namespace node, which has no node in the tree; see <see cref="TryGet"/>.</exception>
    public XPathNode Node =>
        _position == Position.XmlNamespace
            ? throw new InvalidOperationException("The synthesized xml namespace node has no node in the tree.")
            : new XPathNode(_node);

    /// <summary>Gets the type annotation of the node under the cursor, exact: the annotation of the typed document for an element or attribute that it annotates; otherwise <c>xs:untyped</c> for documents and elements, <c>xs:untypedAtomic</c> for attributes and text, and <c>xs:string</c> for the rest.</summary>
    /// <remarks><see cref="SchemaInfo"/> is the view of the same annotation in the types of the base class library.</remarks>
    /// <exception cref="InvalidOperationException">The cursor is on the synthesized <c>xml</c> namespace node.</exception>
    public XdmTypeId TypeAnnotation
    {
        get
        {
            var node = Node;
            return Annotation(in node, out var type) ? type : node.TypeAnnotation;
        }
    }

    /// <summary>Gets the schema information of the node under the cursor.</summary>
    /// <value>
    /// <see langword="null"/> for an untyped node: a navigator without a typed document, a node that the typed document does not annotate or annotates as untyped, and every node other than an element or attribute.
    /// Otherwise the annotated type as a built-in <see cref="XmlSchemaType"/> (decision D2): the type itself for a built-in type, the nearest built-in base type for a user-defined atomic type,
    /// <c>xs:anySimpleType</c> for a list or union, and <c>xs:anyType</c> for a complex type, with <see cref="IXmlSchemaInfo.IsNil"/> from the typed document.
    /// </value>
    /// <remarks>
    /// <para>Limitations: user-defined types, facets, <see cref="IXmlSchemaInfo.SchemaElement"/>, <see cref="IXmlSchemaInfo.SchemaAttribute"/>, and <see cref="IXmlSchemaInfo.MemberType"/> are not reported (they are <see langword="null"/>), and <see cref="IXmlSchemaInfo.IsDefault"/> is <see langword="false"/>; <see cref="TypeAnnotation"/> keeps the exact annotation.</para>
    /// <para><see cref="IXmlSchemaInfo.Validity"/> is <see cref="XmlSchemaValidity.Valid"/> for a node annotated with a specific type and <see cref="XmlSchemaValidity.NotKnown"/> for <c>xs:anySimpleType</c> and <c>xs:anyType</c>: the typed document gives the same annotation to a list, a union, and an invalid node, so a valid list cannot be told from an invalid node, and <see cref="XmlSchemaValidity.Invalid"/> is never reported.</para>
    /// </remarks>
    public override IXmlSchemaInfo? SchemaInfo
    {
        get
        {
            if (!TryAnnotated(out var node, out var type))
            {
                return null;
            }

            return new NavigatorSchemaInfo(
                NavigatorTypes.SchemaTypeOf(type),
                _typed!.IsNilled(in node),
                NavigatorTypes.IsGeneric(type) ? XmlSchemaValidity.NotKnown : XmlSchemaValidity.Valid
            );
        }
    }

    /// <summary>Gets the typed value of the node under the cursor.</summary>
    /// <value>
    /// For a node annotated by the typed document, the value in the CLR types of the base class library (<c>xs:int</c> is <see cref="int"/>, <c>xs:integer</c> is <see cref="decimal"/>, <c>xs:date</c> is <see cref="DateTime"/>, <c>xs:QName</c> is <see cref="XmlQualifiedName"/>),
    /// from the typed value of the typed document: for an empty element with a default, the default. Otherwise the string value.
    /// </value>
    /// <remarks>
    /// <para>One item is the scalar, several items are an array of the common CLR type (<see cref="object"/> when the items differ), and no item of a list or union is an empty <see cref="object"/> array. Limitation: the annotation of a list
    /// does not say that it is one, so a list of one item is the scalar, where the base class library gives an array of one item. For a union the value is that of the accepting member (the base class library cannot convert it).</para>
    /// <para>An element with element-only content has its string value, as in the base class library. A nilled element has no typed value and raises <see cref="XmlSchemaException"/>, as in the base class library; <see cref="ValueType"/> is the type of its annotation.</para>
    /// </remarks>
    /// <exception cref="XmlSchemaException">The cursor is on a nilled element.</exception>
    public override object TypedValue
    {
        get
        {
            var outcome = Resolve(out var value, out _);
            return outcome switch
            {
                Outcome.Untyped => base.TypedValue,
                Outcome.Nilled => ThrowNilled(),
                Outcome.Text => Value,
                _ => value!,
            };
        }
    }

    /// <summary>Gets the CLR type of <see cref="TypedValue"/>.</summary>
    public override Type ValueType =>
        Resolve(out var value, out var type) switch
        {
            Outcome.Untyped => base.ValueType,
            Outcome.Nilled => NavigatorTypes.ValueTypeOf(type),
            Outcome.Text => typeof(string),
            _ => value!.GetType(),
        };

    /// <inheritdoc />
    public override bool ValueAsBoolean =>
        Resolve(out _, out _) == Outcome.Untyped ? base.ValueAsBoolean : (bool)ValueAs(typeof(bool));

    /// <inheritdoc />
    public override DateTime ValueAsDateTime =>
        Resolve(out _, out _) == Outcome.Untyped ? base.ValueAsDateTime : (DateTime)ValueAs(typeof(DateTime));

    /// <inheritdoc />
    public override double ValueAsDouble =>
        Resolve(out _, out _) == Outcome.Untyped ? base.ValueAsDouble : (double)ValueAs(typeof(double));

    /// <inheritdoc />
    public override int ValueAsInt =>
        Resolve(out _, out _) == Outcome.Untyped ? base.ValueAsInt : (int)ValueAs(typeof(int));

    /// <inheritdoc />
    public override long ValueAsLong =>
        Resolve(out _, out _) == Outcome.Untyped ? base.ValueAsLong : (long)ValueAs(typeof(long));

    /// <inheritdoc />
    /// <exception cref="InvalidCastException">The typed value cannot be converted to <paramref name="returnType"/>.</exception>
    /// <exception cref="XmlSchemaException">The cursor is on a nilled element.</exception>
    public override object ValueAs(Type returnType, IXmlNamespaceResolver? nsResolver)
    {
        ArgumentNullException.ThrowIfNull(returnType);

        var outcome = Resolve(out var value, out _, out var datatype);
        switch (outcome)
        {
            case Outcome.Untyped:
                return base.ValueAs(returnType, nsResolver);
            case Outcome.Nilled:
                return ThrowNilled();
            case Outcome.Text:
                value = Value;
                break;
        }

        if (returnType.IsInstanceOfType(value))
        {
            return value!;
        }

        if (returnType == typeof(string) && value is Array)
        {
            return Value;
        }

        if (value is Array || datatype is null)
        {
            throw new InvalidCastException(
                $"The typed value of type {value!.GetType().Name} cannot be converted to {returnType.Name}."
            );
        }

        // The converters of the base class library convert a number only along the lines of the value space (an xs:int to a double is not one of them); a numeric conversion is lossless or fails.
        if (NavigatorTypes.IsNumeric(value!.GetType()) && NavigatorTypes.IsNumeric(returnType))
        {
            try
            {
                return Convert.ChangeType(value, returnType, CultureInfo.InvariantCulture)!;
            }
            catch (OverflowException exception)
            {
                throw new InvalidCastException(exception.Message, exception);
            }
        }

        return datatype.ChangeType(value, returnType, nsResolver ?? new XmlNamespaceManager(_names.Table));
    }

    /// <inheritdoc />
    public override XmlNameTable NameTable => _names.Table;

    /// <inheritdoc />
    public override XPathNodeType NodeType =>
        _position != Position.Node
            ? XPathNodeType.Namespace
            : _node.Kind switch
            {
                XmlNodeKind.Document => XPathNodeType.Root,
                XmlNodeKind.Element => XPathNodeType.Element,
                XmlNodeKind.Attribute => XPathNodeType.Attribute,
                XmlNodeKind.Comment => XPathNodeType.Comment,
                XmlNodeKind.ProcessingInstruction => XPathNodeType.ProcessingInstruction,
                XmlNodeKind.Namespace => XPathNodeType.Namespace,
                _ => XPathNodeType.Text,
            };

    /// <inheritdoc />
    public override string LocalName
    {
        get
        {
            if (_position == Position.XmlNamespace)
            {
                return _names.Atomize(XmlPrefix);
            }

            return
                NodeType
                    is XPathNodeType.Element
                        or XPathNodeType.Attribute
                        or XPathNodeType.ProcessingInstruction
                        or XPathNodeType.Namespace
                ? Names().Local
                : string.Empty;
        }
    }

    /// <inheritdoc />
    public override string Name
    {
        get
        {
            var type = NodeType;
            return type is XPathNodeType.Element or XPathNodeType.Attribute ? Names().Qualified(_names) : LocalName;
        }
    }

    /// <inheritdoc />
    public override string NamespaceURI =>
        NodeType is XPathNodeType.Element or XPathNodeType.Attribute ? Names().NamespaceUri : string.Empty;

    /// <inheritdoc />
    public override string Prefix =>
        NodeType is XPathNodeType.Element or XPathNodeType.Attribute ? Names().Prefix : string.Empty;

    /// <inheritdoc />
    public override string Value => _position == Position.XmlNamespace ? XmlNamespaceUri : _node.StringValue;

    /// <inheritdoc />
    public override string BaseURI => _node.Tree!.Document.BaseUriString ?? string.Empty;

    /// <inheritdoc />
    public override bool IsEmptyElement => false;

    /// <inheritdoc />
    public override bool HasChildren => _position == Position.Node && !_node.FirstChild.IsEmpty;

    /// <inheritdoc />
    public override bool HasAttributes =>
        _position == Position.Node && _node.Kind == XmlNodeKind.Element && !_node.FirstAttribute.IsEmpty;

    /// <summary>Unwraps the node of a navigator of this type.</summary>
    /// <param name="navigator">The navigator; one of another implementation is not unwrapped.</param>
    /// <param name="node">The node under the cursor when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when <paramref name="navigator"/> is an <see cref="XPathTreeNavigator"/> on a node of the tree; <see langword="false"/> for another kind and for the synthesized <c>xml</c> namespace node.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="navigator"/> is <see langword="null"/>.</exception>
    public static bool TryGet(XPathNavigator navigator, out XPathNode node)
    {
        ArgumentNullException.ThrowIfNull(navigator);

        if (navigator is XPathTreeNavigator { _position: not Position.XmlNamespace } own)
        {
            node = new XPathNode(own._node);
            return true;
        }

        node = default;
        return false;
    }

    internal static XPathTreeNavigator Create(XmlNode node, IXPathTypedDocument? typed)
    {
        var kind = node.Kind;

        // A document type or entity reference node exists only when a tree was built with the opt-in; the data model has neither.
        ArgumentOutOfRangeException.ThrowIfEqual((int)kind, (int)XmlNodeKind.DocumentType, nameof(node));
        ArgumentOutOfRangeException.ThrowIfEqual((int)kind, (int)XmlNodeKind.EntityReference, nameof(node));

        // A namespace node of the tree is shared with the descendants of its declaring element: it is seen from the declaring element.
        return kind == XmlNodeKind.Namespace
            ? new XPathTreeNavigator(NavigatorNames.For(node.Tree!), typed, node, node.Parent.Index, Position.Namespace)
            : new XPathTreeNavigator(NavigatorNames.For(node.Tree!), typed, node, 0, Position.Node);
    }

    /// <inheritdoc />
    public override XPathNavigator Clone() => new XPathTreeNavigator(this);

    /// <inheritdoc />
    public override bool MoveToFirstChild()
    {
        if (_position != Position.Node || _node.Kind is not (XmlNodeKind.Document or XmlNodeKind.Element))
        {
            return false;
        }

        return Take(_node.FirstChild);
    }

    /// <inheritdoc />
    public override bool MoveToNext() =>
        _position == Position.Node && _node.Kind != XmlNodeKind.Attribute && Take(_node.NextSibling);

    /// <inheritdoc />
    public override bool MoveToPrevious()
    {
        if (_position != Position.Node || _node.Kind is XmlNodeKind.Document or XmlNodeKind.Attribute)
        {
            return false;
        }

        var parent = _node.Parent;
        if (parent.IsEmpty)
        {
            return false;
        }

        // The tree has no previous-sibling link: scan from the first child.
        var previous = default(XmlNode);
        for (var sibling = parent.FirstChild; !sibling.IsEmpty; sibling = sibling.NextSibling)
        {
            if (sibling == _node)
            {
                return Take(previous);
            }

            previous = sibling;
        }

        return false;
    }

    /// <inheritdoc />
    public override bool MoveToParent()
    {
        switch (_position)
        {
            case Position.Namespace:
                _node = OwnerNode();
                _position = Position.Node;
                return true;
            case Position.XmlNamespace:
                _position = Position.Node;
                return true;
            default:
                return _node.Kind != XmlNodeKind.Document && Take(_node.Parent);
        }
    }

    /// <inheritdoc />
    public override void MoveToRoot()
    {
        _node = _node.Tree!.Document;
        _position = Position.Node;
    }

    /// <inheritdoc />
    public override bool MoveToFirstAttribute() =>
        _position == Position.Node && _node.Kind == XmlNodeKind.Element && Take(_node.FirstAttribute);

    /// <inheritdoc />
    public override bool MoveToNextAttribute() =>
        _position == Position.Node && _node.Kind == XmlNodeKind.Attribute && Take(_node.NextAttribute);

    /// <inheritdoc />
    public override bool MoveToFirstNamespace(XPathNamespaceScope namespaceScope)
    {
        if (_position != Position.Node || _node.Kind != XmlNodeKind.Element)
        {
            return false;
        }

        var element = _node;
        var row = SkipRejected(element.FirstNamespace, element, namespaceScope);
        if (!row.IsEmpty)
        {
            _owner = element.Index;
            _node = row;
            _position = Position.Namespace;
            return true;
        }

        return TakeXmlNamespace(element, namespaceScope);
    }

    /// <inheritdoc />
    public override bool MoveToNextNamespace(XPathNamespaceScope namespaceScope)
    {
        if (_position != Position.Namespace)
        {
            return false;
        }

        var element = OwnerNode();
        var row = SkipRejected(_node.NextNamespace, element, namespaceScope);
        if (!row.IsEmpty)
        {
            _node = row;
            return true;
        }

        return TakeXmlNamespace(element, namespaceScope);
    }

    /// <inheritdoc />
    public override bool MoveTo(XPathNavigator other)
    {
        if (other is not XPathTreeNavigator target || !ReferenceEquals(target._node.Tree, _node.Tree))
        {
            return false;
        }

        _node = target._node;
        _owner = target._owner;
        _position = target._position;
        return true;
    }

    /// <inheritdoc />
    public override bool MoveToId(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        // The same source as fn:id: the ID types of the attribute declarations of the document type.
        var index = ElementIdIndex.For(_node.Tree!, UntypedAnnotationSource.Instance);
        if (!index.TryGetIdElement(id, out var element))
        {
            return false;
        }

        _node = element;
        _position = Position.Node;
        return true;
    }

    /// <inheritdoc />
    public override bool IsSamePosition(XPathNavigator other) =>
        other is XPathTreeNavigator target
        && ReferenceEquals(target._node.Tree, _node.Tree)
        && target._position == _position
        && target._node == _node
        && (_position == Position.Node || target._owner == _owner);

    /// <inheritdoc />
    public override XmlNodeOrder ComparePosition(XPathNavigator? nav)
    {
        if (nav is not XPathTreeNavigator other || !ReferenceEquals(other._node.Tree, _node.Tree))
        {
            return XmlNodeOrder.Unknown;
        }

        if (IsSamePosition(other))
        {
            return XmlNodeOrder.Same;
        }

        // A namespace node sorts after its element and before the attributes and children of that element: it is ordered by the element
        // that it is seen from, then by the kind of position, then by its row.
        var anchor = Anchor().CompareDocumentOrder(other.Anchor());
        if (anchor == 0)
        {
            anchor = Rank().CompareTo(other.Rank());
            if (anchor == 0)
            {
                anchor = _node.CompareDocumentOrder(other._node);
            }
        }

        return anchor < 0 ? XmlNodeOrder.Before : XmlNodeOrder.After;
    }

    private static object ThrowNilled() => throw new XmlSchemaException("The nilled element has no typed value.");

    private enum Outcome
    {
        // The node is untyped: the base class library semantics (strings).
        Untyped,

        // The node is annotated and nilled.
        Nilled,

        // The node is annotated but has no typed value of its own: the string value stands for it.
        Text,

        // The node has a typed value.
        Typed,
    }

    // The typed document annotates an element or attribute under the cursor with a type other than the untyped ones.
    private bool TryAnnotated(out XPathNode node, out XdmTypeId type)
    {
        node = default;
        type = default;
        if (
            _typed is null
            || _position != Position.Node
            || _node.Kind is not (XmlNodeKind.Element or XmlNodeKind.Attribute)
        )
        {
            return false;
        }

        node = new XPathNode(_node);
        return _typed.TryGetTypeAnnotation(in node, out type)
            && type != XdmTypeId.Untyped
            && type != XdmTypeId.UntypedAtomic;
    }

    private bool Annotation(in XPathNode node, out XdmTypeId type)
    {
        type = default;
        return _typed is not null
            && _position == Position.Node
            && _node.Kind is XmlNodeKind.Element or XmlNodeKind.Attribute
            && _typed.TryGetTypeAnnotation(in node, out type);
    }

    private Outcome Resolve(out object? value, out XdmTypeId type) => Resolve(out value, out type, out _);

    private Outcome Resolve(out object? value, out XdmTypeId type, out XmlSchemaDatatype? datatype)
    {
        value = null;
        datatype = null;
        if (!TryAnnotated(out var node, out type))
        {
            return Outcome.Untyped;
        }

        if (_typed!.IsNilled(in node))
        {
            datatype = NavigatorTypes.SchemaTypeOf(type)?.Datatype;
            return Outcome.Nilled;
        }

        if (!_typed.HasTypedValue(in node) || !_typed.TryGetTypedValue(in node, out var values))
        {
            return Outcome.Text;
        }

        value = NavigatorTypes.ToValue(in values, type, out datatype);
        return Outcome.Typed;
    }

    private int Rank() => (int)_position;

    private XmlNode Anchor() => _position == Position.Namespace ? OwnerNode() : _node;

    private XmlNode OwnerNode() =>
        _position switch
        {
            Position.Namespace => new XmlNode(_node.Tree!, _owner),
            _ => _node,
        };

    // The strings of the name under the cursor, atomized once: reads of the same name (the usual walk over siblings) take no lock.
    private CachedName Names()
    {
        var name = _node.Name;
        if (_cache is { } cache && cache.Name == name)
        {
            return cache;
        }

        var table = _node.Tree!.Names;
        cache = new CachedName(
            name,
            _names.Atomize(table.GetString(name.Local)),
            _names.Atomize(table.GetString(name.Prefix)),
            _names.Atomize(table.GetString(name.NamespaceUri))
        );
        _cache = cache;
        return cache;
    }

    private bool Take(XmlNode node)
    {
        if (node.IsEmpty)
        {
            return false;
        }

        _node = node;
        _position = Position.Node;
        return true;
    }

    private bool TakeXmlNamespace(XmlNode element, XPathNamespaceScope scope)
    {
        if (scope != XPathNamespaceScope.All || DeclaresXml(element))
        {
            return false;
        }

        _node = element;
        _owner = element.Index;
        _position = Position.XmlNamespace;
        return true;
    }

    private static bool DeclaresXml(XmlNode element)
    {
        for (var row = element.FirstNamespace; !row.IsEmpty; row = row.NextNamespace)
        {
            if (IsXml(row))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsXml(XmlNode row) =>
        string.Equals(row.Tree!.Names.GetString(row.Name.Local), XmlPrefix, StringComparison.Ordinal);

    // Local keeps a namespace node only when the parent element has no namespace node with the same prefix and URI.
    private static XmlNode SkipRejected(XmlNode row, XmlNode element, XPathNamespaceScope scope)
    {
        while (!row.IsEmpty)
        {
            var accepted = scope switch
            {
                XPathNamespaceScope.ExcludeXml => !IsXml(row),
                XPathNamespaceScope.Local => !InheritedFromParent(row, element),
                _ => true,
            };
            if (accepted)
            {
                return row;
            }

            row = row.NextNamespace;
        }

        return default;
    }

    private static bool InheritedFromParent(XmlNode row, XmlNode element)
    {
        var parent = element.Parent;
        if (parent.IsEmpty || parent.Kind != XmlNodeKind.Element)
        {
            return false;
        }

        var prefix = row.Name.Local;
        var uri = row.StringValue;
        for (var candidate = parent.FirstNamespace; !candidate.IsEmpty; candidate = candidate.NextNamespace)
        {
            if (candidate.Name.Local == prefix && string.Equals(candidate.StringValue, uri, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class CachedName(XmlName name, string local, string prefix, string namespaceUri)
    {
        private string? _qualified;

        internal XmlName Name { get; } = name;

        internal string Local { get; } = local;

        internal string Prefix { get; } = prefix;

        internal string NamespaceUri { get; } = namespaceUri;

        internal string Qualified(NavigatorNames names) =>
            _qualified ??= Prefix.Length == 0 ? Local : names.Atomize(string.Concat(Prefix, ":", Local));
    }
}
