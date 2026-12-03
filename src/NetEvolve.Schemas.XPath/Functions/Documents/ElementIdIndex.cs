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
/// The ID values of one tree for <c>fn:element-with-id</c>, found in one pass in document order: for every value the first element that
/// has it, by an attribute of type ID in the document type declaration (the element that owns the attribute) or by a child element whose type
/// annotation is <c>xs:ID</c> or derives from it (the parent of that child), as the annotation source of the evaluation context says.
/// </summary>
/// <remarks>
/// <para>
/// The index depends on the annotation source as well as on the tree, so it is kept per source and tree for as long as both live; a source
/// that gives no annotation (<see cref="UntypedAnnotationSource"/>) has the index of attributes only, which is the lookup structure of
/// <see cref="IdIndex"/>.
/// </para>
/// <para>
/// Limitations: the annotation of an element is the data model type, the nearest built-in ancestor of its schema type, so an element of a list
/// type or a union type of <c>xs:ID</c> is <c>xs:anySimpleType</c> there and is no ID; the typed value is read as the string value of the element,
/// trimmed. An element that is the root of the tree has no parent and gives no entry.
/// </para>
/// </remarks>
internal sealed class ElementIdIndex
{
    private static readonly XdmTypeId IdType = XdmTypes.Get("ID");

    private static readonly ConditionalWeakTable<
        IXdmTypeAnnotationSource,
        ConditionalWeakTable<XmlTree, ElementIdIndex>
    > Indexes = new();

    private readonly Dictionary<string, XmlNode> _elements = new(StringComparer.Ordinal);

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

    /// <summary>Gets the first element in document order that has an ID value.</summary>
    /// <param name="id">The ID value.</param>
    /// <param name="element">The element when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when an element has the ID.</returns>
    internal bool TryGetElement(string id, out XmlNode element)
    {
        ArgumentNullException.ThrowIfNull(id);

        return _elements.TryGetValue(id, out element);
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
                index.AddAttributes(node);
                index.AddTypedElement(node, annotations);
            }

            node = IdIndex.Next(node, root);
        }

        return index;
    }

    private void AddAttributes(XmlNode element)
    {
        for (var attribute = element.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            if (attribute.AttributeType == DtdAttributeType.Id)
            {
                Add(attribute.StringValue, element);
            }
        }
    }

    // The element of type xs:ID is a child of the element that has the ID; the document node has no such child, so the root element gives none.
    private void AddTypedElement(XmlNode element, IXdmTypeAnnotationSource annotations)
    {
        var parent = element.Parent;
        if (
            parent.Kind == XmlNodeKind.Element
            && XdmTypes.IsDerivedFrom(annotations.GetTypeAnnotation(new XPathNode(element)), IdType)
        )
        {
            Add(element.StringValue, parent);
        }
    }

    // The first element in document order keeps the ID; a later one with the same value is not found by it.
    private void Add(string id, XmlNode element)
    {
        var position = 0;
        if (IdIndex.TryReadToken(id, ref position, out var token) && !_elements.ContainsKey(token))
        {
            _elements.Add(token, element);
        }
    }
}
