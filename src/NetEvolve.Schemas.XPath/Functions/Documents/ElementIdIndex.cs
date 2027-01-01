namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The ID and IDREF values of one tree for <c>fn:element-with-id</c>, <c>fn:id</c>, and <c>fn:idref</c>, found in one pass in document order: for every value the
/// first element that has it, by an attribute of type ID (the element that owns the attribute), or by a child element of type ID (the parent
/// of that child for <c>fn:element-with-id</c>, the child itself for <c>fn:id</c>), as the document type declaration and the annotation
/// source of the evaluation context say. The IDREF values are the tokens of the attributes of a DTD type IDREF or IDREFS and of the nodes of
/// type <c>xs:IDREF</c> or a type derived from it.
/// </summary>
/// <remarks>
/// <para>
/// The index depends on the annotation source as well as on the tree, so it is kept per source and tree for as long as both live; a source
/// that gives no annotation (<see cref="UntypedAnnotationSource"/>) has the index of attributes only, which is the lookup structure of
/// <see cref="IdIndex"/>.
/// </para>
/// <para>
/// A node is an ID by the <c>is-id</c> accessor of the data model: its typed value is exactly one atomic value of type <c>xs:ID</c> or a type
/// derived from it, so a list type of <c>xs:ID</c> with one item is an ID and a union type is one when the accepting member is. A source without
/// a typed value for the node is asked for the type annotation instead.
/// </para>
/// <para>
/// Limitations: the value of an ID is read as the string value of the node, trimmed. For <c>fn:element-with-id</c> an element that is the
/// root of the tree has no parent and gives no entry.
/// </para>
/// </remarks>
internal sealed class ElementIdIndex
{
    private static readonly XdmTypeId IdType = XdmTypes.Get("ID");
    private static readonly XdmTypeId IdRefType = XdmTypes.Get("IDREF");

    private static readonly ConditionalWeakTable<
        IXdmTypeAnnotationSource,
        ConditionalWeakTable<XmlTree, ElementIdIndex>
    > Indexes = new();

    private readonly Dictionary<string, XmlNode> _elements = new(StringComparer.Ordinal);
    private readonly Dictionary<string, XmlNode> _typed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<XmlNode>> _references = new(StringComparer.Ordinal);

    private ElementIdIndex() { }

    /// <summary>Gets the index of a tree for an annotation source, building it on first use.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="annotations">The annotation source of the evaluation context.</param>
    /// <returns>The index.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> or <paramref name="annotations"/> is <see langword="null"/>.</exception>
    internal static ElementIdIndex For(XmlTree tree, IXdmTypeAnnotationSource annotations)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(annotations);

        return Indexes
            .GetValue(annotations, static _ => new ConditionalWeakTable<XmlTree, ElementIdIndex>())
            .GetValue(tree, source => Build(source, annotations));
    }

    /// <summary>Gets the first element in document order that is the ID of <c>fn:id</c>: the owner of an ID attribute, or an element of type ID.</summary>
    /// <param name="id">The ID value.</param>
    /// <param name="element">The element when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when an element is the ID.</returns>
    internal bool TryGetIdElement(string id, out XmlNode element)
    {
        ArgumentNullException.ThrowIfNull(id);

        return _typed.TryGetValue(id, out element);
    }

    /// <summary>Gets the first element in document order that has an ID value.</summary>
    /// <param name="id">The ID value.</param>
    /// <param name="element">The element when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when an element has the ID.</returns>
    internal bool TryGetElement(string id, out XmlNode element)
    {
        ArgumentNullException.ThrowIfNull(id);

        return _elements.TryGetValue(id, out element);
    }

    /// <summary>Gets the attributes and elements in document order whose IDREF value names an ID: an attribute of a DTD type IDREF or IDREFS, or a node of type IDREF.</summary>
    /// <param name="id">The ID value.</param>
    /// <param name="nodes">The nodes when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when a node names the ID.</returns>
    internal bool TryGetReferences(string id, out List<XmlNode>? nodes)
    {
        ArgumentNullException.ThrowIfNull(id);

        return _references.TryGetValue(id, out nodes);
    }

    private static ElementIdIndex Build(XmlTree tree, IXdmTypeAnnotationSource annotations)
    {
        var index = new ElementIdIndex();
        var root = tree.Document;
        var node = root;
        while (!node.IsEmpty)
        {
            if (node.Kind == XmlNodeKind.Element)
            {
                index.AddAttributes(node, annotations);
                index.AddTypedElement(node, annotations);
                index.AddReferences(node, annotations);
            }

            node = IdIndex.Next(node, root);
        }

        return index;
    }

    private void AddAttributes(XmlNode element, IXdmTypeAnnotationSource annotations)
    {
        for (var attribute = element.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            if (
                attribute.AttributeType == DtdAttributeType.Id
                || IsId(new XPathNode(attribute), annotations)
                || IsTypedXmlId(attribute, annotations)
            )
            {
                Add(_elements, attribute.StringValue, element);
                Add(_typed, attribute.StringValue, element);
            }
        }
    }

    // The is-id accessor gives an attribute named xml:id the value true in the tree that a validation returned, whatever type the schema gave it; an attribute that the schema does not declare has none.
    private static bool IsTypedXmlId(XmlNode attribute, IXdmTypeAnnotationSource annotations) =>
        annotations is not UntypedAnnotationSource
        && ValidatedTreeAnnotationSource.TryGetTypedDocument(new XPathNode(attribute), out var document)
        && document is not null
        && !attribute.Name.NamespaceUri.IsEmpty
        && string.Equals(attribute.Tree!.Names.GetString(attribute.Name.Local), "id", StringComparison.Ordinal)
        && string.Equals(
            attribute.Tree!.Names.GetString(attribute.Name.NamespaceUri),
            "http://www.w3.org/XML/1998/namespace",
            StringComparison.Ordinal
        );

    // The element of type xs:ID is a child of the element that has the ID; the document node has no such child, so the root element gives none
    // for fn:element-with-id, while fn:id returns the element of type ID itself.
    private void AddTypedElement(XmlNode element, IXdmTypeAnnotationSource annotations)
    {
        if (!IsId(new XPathNode(element), annotations))
        {
            return;
        }

        var value = element.StringValue;
        Add(_typed, value, element);
        var parent = element.Parent;
        if (parent.Kind == XmlNodeKind.Element)
        {
            Add(_elements, value, parent);
        }
    }

    // The is-idrefs accessor: the attributes of the element and the element itself, in this order.
    private void AddReferences(XmlNode element, IXdmTypeAnnotationSource annotations)
    {
        for (var attribute = element.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            if (attribute.AttributeType is DtdAttributeType.IdRef or DtdAttributeType.IdRefs)
            {
                AddReference(attribute, attribute.StringValue);
            }
            else
            {
                AddTypedReferences(attribute, annotations);
            }
        }

        AddTypedReferences(element, annotations);
    }

    // The is-idrefs accessor: one or more typed values, each of xs:IDREF or a type derived from it (a list type per item, a union type by its
    // accepting member); a source without a typed value for the node says it by its annotation, which then names one value.
    private void AddTypedReferences(XmlNode node, IXdmTypeAnnotationSource annotations)
    {
        if (annotations is UntypedAnnotationSource)
        {
            return;
        }

        var item = new XPathNode(node);
        if (annotations.TryGetTypedValues(in item, out var values))
        {
            if (values.Count == 0)
            {
                return;
            }

            for (var i = 0; i < values.Count; i++)
            {
                if (!XdmTypes.IsDerivedFrom(values[i].TypeId, IdRefType))
                {
                    return;
                }
            }

            for (var i = 0; i < values.Count; i++)
            {
                _ = values[i].TryGetString(out var text);
                AddReference(node, text ?? string.Empty);
            }
        }
        else if (XdmTypes.IsDerivedFrom(annotations.GetTypeAnnotation(in item), IdRefType))
        {
            AddReference(node, node.StringValue);
        }
    }

    // Every token of the value names an ID; a node that repeats a token is listed once.
    private void AddReference(XmlNode node, string value)
    {
        var position = 0;
        while (IdIndex.TryReadToken(value, ref position, out var token))
        {
            if (!_references.TryGetValue(token, out var list))
            {
                list = [];
                _references.Add(token, list);
            }

            if (list.Count == 0 || list[list.Count - 1] != node)
            {
                list.Add(node);
            }
        }
    }

    // The is-idrefs accessor as a truth value, by the typed values or else the annotation.
    internal static bool IsIdRefs(in XPathNode node, IXdmTypeAnnotationSource annotations)
    {
        if (annotations is UntypedAnnotationSource)
        {
            return false;
        }

        if (!annotations.TryGetTypedValues(in node, out var values))
        {
            return XdmTypes.IsDerivedFrom(annotations.GetTypeAnnotation(in node), IdRefType);
        }

        for (var i = 0; i < values.Count; i++)
        {
            if (!XdmTypes.IsDerivedFrom(values[i].TypeId, IdRefType))
            {
                return false;
            }
        }

        return values.Count > 0;
    }

    // The is-id accessor: one typed value of xs:ID or a type derived from it; a source without a typed value for the node says it by its annotation.
    internal static bool IsId(in XPathNode node, IXdmTypeAnnotationSource annotations)
    {
        if (annotations is UntypedAnnotationSource)
        {
            return false;
        }

        if (annotations.TryGetTypedValues(in node, out var values))
        {
            return values.Count == 1 && XdmTypes.IsDerivedFrom(values[0].TypeId, IdType);
        }

        return XdmTypes.IsDerivedFrom(annotations.GetTypeAnnotation(in node), IdType);
    }

    // The first element in document order keeps the ID; a later one with the same value is not found by it.
    private static void Add(Dictionary<string, XmlNode> map, string id, XmlNode element)
    {
        var position = 0;
        if (IdIndex.TryReadToken(id, ref position, out var token) && !map.ContainsKey(token))
        {
            map.Add(token, element);
        }
    }
}
