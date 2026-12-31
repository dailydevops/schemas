namespace NetEvolve.Schemas.Xsd.Validation.Annotations;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.Validation.Core;
using NetEvolve.Schemas.Xsd.XPathSchema;

/// <summary>
/// Reads the annotations of one run tree-based, by the nodes of a tree of the same document: it fills the annotation slot of the XPath
/// node adapter, so that atomization returns the typed value of an annotated node and <c>instance of</c> sees its type (XSD-16, #305;
/// design #146 DP-18). The validator streams the annotations into an <see cref="AnnotationTable"/> by ordinal; this class maps the nodes
/// of the tree to those ordinals with one preorder walk when it is created, so a lookup is constant time and the source is safe for
/// concurrent reads.
/// </summary>
/// <remarks>
/// <para>
/// The tree must be built from the same input as the run, so that the n-th element of the tree is the n-th element start event of the
/// validator; the attribute index counts the attributes of the element in source order without the attributes of the schema instance
/// namespace that control assessment, which the validator hands to no listener (XSD-55, #308). A tree that was not built from the validator run, such as the input of the run, has no node for a defaulted attribute; the copy of a tree run does (XSD-79, #361).
/// </para>
/// <para>
/// Limitations: a node that the validator did not annotate (an unassessed element, a node of another tree) is not annotated and reads as
/// untyped. The source fills the annotation slot of the node adapter completely: a list type yields all its items, a nilled element and
/// empty content yield none, and an element with element-only content raises FOTY0012 on atomization. An evaluation context that carries
/// this source atomizes with it at every operator, conversion, and cast; <see cref="Data"/> applies the atomization of <c>fn:data</c> directly.
/// </para>
/// <para>
/// An empty element that took the default or fixed value of its declaration has no text in the tree; its record keeps the value, so the typed
/// value and the atomization see it (design #146 DP-19), while the string value of the tree node stays empty. A value of <c>xs:QName</c> or
/// <c>xs:NOTATION</c> stays <c>xs:untypedAtomic</c> (#604).
/// </para>
/// </remarks>
internal sealed class AnnotationSource : IXdmTypeAnnotationSource
{
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    private AnnotationTable _table;
    private XmlTree _tree;
    private readonly List<int> _elements = [];
    private readonly XsdSchemaSet? _schema;
    private IReadOnlyList<IXsdSchemaInformation>? _information;

    /// <summary>Initializes a new instance of the <see cref="AnnotationSource"/> class.</summary>
    /// <param name="table">The table that the run filled.</param>
    /// <param name="tree">The tree of the same document.</param>
    /// <param name="assessor">The datatype contract, which tells the accepting member of a union.</param>
    /// <param name="schema">The compiled schema that assessed the run, which tells the schema information; <see langword="null"/> for none.</param>
    internal AnnotationSource(
        AnnotationTable table,
        XmlTree tree,
        ISimpleValueAssessor assessor,
        XsdSchemaSet? schema = null
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(assessor);

        _table = table;
        _tree = tree;
        Assessor = assessor;
        _schema = schema;
        NumberElements();
    }

    /// <summary>Points the source at another table and tree and keeps its buffers, so a consumer that reads many small trees allocates them once.</summary>
    /// <param name="table">The table that the run filled.</param>
    /// <param name="tree">The tree of the same document.</param>
    internal void Reset(AnnotationTable table, XmlTree tree)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(tree);

        _table = table;
        _tree = tree;
        _elements.Clear();
        NumberElements();
    }

    /// <summary>Gets the declaration of an annotated node, <see langword="null"/> unless the run recorded declarations (the full PSVI level).</summary>
    /// <param name="record">The record of the node.</param>
    /// <returns>The declaration.</returns>
    internal IXsdComponent? DeclarationOf(in AnnotationRecord record) => _table.DeclarationOf(in record);

    /// <summary>Gets the validation context and the schema error codes of an annotated node, empty unless the run recorded declarations.</summary>
    /// <param name="record">The record of the node.</param>
    /// <returns>The details.</returns>
    internal PsviDetail DetailOf(in AnnotationRecord record) => _table.DetailOf(in record);

    /// <summary>Gets the element at which the assessment that covers a node began.</summary>
    /// <param name="record">The record of the node.</param>
    /// <returns>The element, the empty node when the run did not record it.</returns>
    internal XmlNode ContextOf(in AnnotationRecord record) =>
        TryGetElement(_table.DetailOf(in record).ContextOrdinal, out var element) ? element : default;

    /// <summary>
    /// Gets the schema information of the run: one entry per target namespace whose components were declared in a schema document, listing
    /// the documents. It is derived from the compiled schema on first use and shared by every annotation of the result.
    /// </summary>
    internal IReadOnlyList<IXsdSchemaInformation> SchemaInformation => _information ??= BuildSchemaInformation();

    private IXsdSchemaInformation[] BuildSchemaInformation()
    {
        if (_schema is null)
        {
            return [];
        }

        var documents = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        for (var k = (int)XsdComponentKind.SimpleType; k <= (int)XsdComponentKind.TypeTable; k++)
        {
            var kind = (XsdComponentKind)k;
            foreach (var name in _schema.NamesOf(kind))
            {
                if (!_schema.TryGet(kind, name, out var component) || component is null)
                {
                    continue;
                }

                var source = component.Location.Source;
                if (
                    source is null
                    && string.Equals(name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
                )
                {
                    // The built-in types belong to no schema document.
                    continue;
                }

                if (!documents.TryGetValue(name.NamespaceName, out var set))
                {
                    documents.Add(name.NamespaceName, set = new SortedSet<string>(StringComparer.Ordinal));
                }

                _ = set.Add(source ?? string.Empty);
            }
        }

        var result = new IXsdSchemaInformation[documents.Count];
        var index = 0;
        foreach (var pair in documents)
        {
            var list = new string[pair.Value.Count];
            pair.Value.CopyTo(list);
            result[index++] = new SchemaInformation(pair.Key, list);
        }

        return result;
    }

    /// <summary>Gets a value indicating whether the run recorded declarations, which is the full PSVI level.</summary>
    internal bool HasDeclarations => _table.HasDeclarations;

    /// <summary>Gets the datatype contract.</summary>
    internal ISimpleValueAssessor Assessor { get; }

    /// <summary>
    /// Gets or sets the schema provider that gives a handle to the user-defined atomic types, so that a typed value carries the type of its
    /// schema and not only its built-in ancestor; <see langword="null"/> keeps the built-in type.
    /// </summary>
    internal XsdXPathSchemaProvider? UserTypes { get; set; }

    /// <summary>Gets the annotation of a node.</summary>
    /// <param name="node">The element or attribute.</param>
    /// <param name="annotation">The annotation.</param>
    /// <returns><see langword="true"/> when the validator annotated the node.</returns>
    public bool TryGetAnnotation(XmlNode node, out XsdAnnotation annotation)
    {
        annotation = default;
        if (!ReferenceEquals(node.Tree, _tree))
        {
            return false;
        }

        AnnotationRecord record;
        switch (node.Kind)
        {
            case XmlNodeKind.Element:
                if (!_table.TryGetElement(OrdinalOf(node), out record))
                {
                    return false;
                }

                break;
            case XmlNodeKind.Attribute:
                if (!TryGetAttributeRecord(node, out record))
                {
                    return false;
                }

                break;
            default:
                return false;
        }

        annotation = new XsdAnnotation(this, node, record);
        return true;
    }

    /// <summary>Gets the element of an ordinal: the reverse of the numbering, which maps an element start event of the run to its node (XSD-79, #361).</summary>
    /// <param name="ordinal">The ordinal of the element start event, counted from one.</param>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> when the tree has an element with that ordinal.</returns>
    internal bool TryGetElement(int ordinal, out XmlNode element)
    {
        if (ordinal < 1 || ordinal > _elements.Count)
        {
            element = default;
            return false;
        }

        element = new XmlNode(_tree, _elements[ordinal - 1]);
        return true;
    }

    /// <inheritdoc />
    public XdmTypeId GetTypeAnnotation(in XPathNode node) =>
        TryGetAnnotation(node.Node, out var annotation) ? annotation.DataModelType : node.TypeAnnotation;

    /// <inheritdoc />
    public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
    {
        if (TryGetAnnotation(node.Node, out var annotation))
        {
            return annotation.TryGetSingleItem(out typedValue);
        }

        typedValue = default;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
    {
        if (TryGetAnnotation(node.Node, out var annotation) && annotation.TypedValueKind != XsdTypedValueKind.None)
        {
            annotation.GetTypedValues(out values);
            return true;
        }

        values = XdmSequence.Empty;
        return false;
    }

    /// <inheritdoc />
    public bool HasTypedValue(in XPathNode node) =>
        !TryGetAnnotation(node.Node, out var annotation) || annotation.TypedValueKind != XsdTypedValueKind.None;

    /// <inheritdoc />
    public bool IsNilled(in XPathNode node) => TryGetAnnotation(node.Node, out var annotation) && annotation.IsNilled;

    /// <summary>Atomizes a sequence the way <c>fn:data</c> does, with the typed values of the annotated nodes.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The atomic sequence: atomic items pass through, and a node yields its typed value or, when it has none here, <c>xs:untypedAtomic</c>.</returns>
    public XdmSequence Data(in XdmSequence sequence) => XPathAtomization.Atomize(sequence, this);

    // The elements are listed in document order, which is ascending by node index, so the ordinal of an element is found by a binary
    // search instead of a dictionary that would cost an entry per element.
    private int OrdinalOf(XmlNode element)
    {
        var position = _elements.BinarySearch(element.Index);
        return position >= 0 ? position + 1 : throw new KeyNotFoundException();
    }

    // The ordinal counts the element start events in document order, starting at 1, as the validator counts them.
    private void NumberElements()
    {
        var node = _tree.Document;
        while (true)
        {
            if (node.Kind == XmlNodeKind.Element)
            {
                _elements.Add(node.Index);
            }

            var child = node.FirstChild;
            if (!child.IsEmpty)
            {
                node = child;
                continue;
            }

            while (node.NextSibling.IsEmpty)
            {
                node = node.Parent;
                if (node.IsEmpty || node.Index == 0)
                {
                    return;
                }
            }

            node = node.NextSibling;
        }
    }

    private bool TryGetAttributeRecord(XmlNode attribute, out AnnotationRecord record)
    {
        record = default;
        var owner = attribute.Parent;
        var index = 0;
        for (var current = owner.FirstAttribute; current != attribute; current = current.NextAttribute)
        {
            if (!IsAssessmentControl(current))
            {
                index++;
            }
        }

        return !IsAssessmentControl(attribute) && _table.TryGetAttribute(OrdinalOf(owner), index, out record);
    }

    // The attributes of the schema instance namespace that control assessment itself reach no listener (XSD-55, #308). This repeats the
    // predicate of the validator (StreamingValidator.IsXsiControl), which is outside this folder.
    private bool IsAssessmentControl(XmlNode attribute)
    {
        var name = attribute.Name;
        return name.NamespaceUri.Value != 0
            && string.Equals(_tree.Names.GetString(name.NamespaceUri), XsiNamespace, StringComparison.Ordinal)
            && _tree.Names.GetString(name.Local) is "type" or "nil" or "schemaLocation" or "noNamespaceSchemaLocation";
    }
}
