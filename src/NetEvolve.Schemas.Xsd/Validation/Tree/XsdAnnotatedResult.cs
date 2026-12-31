#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the annotated result and its annotations (design #146 DP-1, DP-18)

namespace NetEvolve.Schemas.Xsd;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Validation.Annotations;
using NetEvolve.Schemas.Xsd.Validation.Tree;
using NetEvolve.Schemas.Xsd.XPathSchema;
using ValidationResult = NetEvolve.Schemas.ValidationResult;

/// <summary>The outcome of a tree validation: the issues and the annotated tree (XSD-79, #361; design #146 DP-18).</summary>
/// <remarks>
/// <para>
/// The annotated tree is a copy of the validated document or subtree, built while the pump feeds the validator; the input tree is not modified
/// and has no annotations. A subtree result is a document whose only child is the element. Positions of elements are those of the input.
/// The copy holds what the schema adds (design #146 DP-19, option A): a defaulted attribute is an attribute node after the specified ones, for
/// which <see cref="XmlNode.IsSpecified"/> is <see langword="false"/>, and the default or fixed value of an empty element is its text.
/// </para>
/// <para>
/// The <see cref="Document"/> shares the name table of the validator run, which is mutable and not thread-safe; read the result from one
/// thread at a time. <see cref="TryGetIssueNode"/> is a linear scan over the issues, which suits the few issues of a document; it is not
/// meant for a loop over thousands of issues.
/// </para>
/// <para>
/// Limitations: the model holds no
/// document type declaration and no unparsed entities, so a case that depends on them can differ from the streaming path (#731); an XPath
/// expression reads the type annotations and typed values of the annotated tree when the result is set as
/// <c>XPathEvaluationContext.TypedDocument</c>, because the result implements <see cref="IXPathTypedDocument"/>; a user-defined atomic type, named
/// or anonymous, is annotated by its handle, and a typed value carries it, only when the schema provider of the validator resolves it, and
/// <c>schema-element()</c> and <c>schema-attribute()</c> are not supported (#2307); the type annotation functions of XPath 4.0 describe a
/// complex type, and an anonymous atomic type, only through this result; an anonymous list or union type is reported by its built-in data model type; an issue of an attribute maps to the element that owns it. The type of an annotation is the declared or <c>xsi:type</c> type, and
/// anonymous types have no name (#792); they have none in the type annotation functions either (#3422).
/// </para>
/// </remarks>
public sealed class XsdAnnotatedResult : IXPathTypedDocument, IXdmNodeTypeSource, IXdmNodeContentSource
{
    private readonly AnnotationSource _source;
    private readonly TreeIssueLog _issues;
    private readonly IXPathSchemaProvider? _provider;

    internal XsdAnnotatedResult(
        ValidationResult result,
        XmlDocumentTree document,
        AnnotationSource source,
        TreeIssueLog issues,
        IXPathSchemaProvider? provider = null
    )
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(issues);

        Result = result;
        Document = document;
        _source = source;
        _issues = issues;
        _provider = provider;
    }

    /// <summary>Gets the issues.</summary>
    public ValidationResult Result { get; }

    /// <summary>Gets the annotated tree: a copy of the validated document or subtree, whose nodes the annotations belong to.</summary>
    public XmlDocumentTree Document { get; }

    /// <summary>Gets the annotation of a node of <see cref="Document"/>.</summary>
    /// <param name="node">The element or attribute.</param>
    /// <param name="annotation">The annotation.</param>
    /// <returns><see langword="true"/> when the validator annotated the node; <see langword="false"/> for a node that is not an element or attribute of <see cref="Document"/>, and for a node the validator did not assess.</returns>
    public bool TryGetAnnotation(XmlNode node, out XsdAnnotation annotation) =>
        _source.TryGetAnnotation(node, out annotation);

    /// <summary>Gets the node of an issue of <see cref="Result"/>.</summary>
    /// <param name="issue">The issue.</param>
    /// <param name="node">The element that was open when the issue was reported, or the document node for an issue that a listener reports at the end of the run, such as an IDREF without an ID, although its location points at an element; an issue of an attribute belongs to its element.</param>
    /// <returns><see langword="true"/> when the issue belongs to <see cref="Result"/>.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="issue"/> is <see langword="null"/>.</exception>
    public bool TryGetIssueNode(ValidationIssue issue, out XmlNode node)
    {
        ArgumentNullException.ThrowIfNull(issue);

        var issues = Result.Issues;
        for (var i = 0; i < issues.Count && i < _issues.Count; i++)
        {
            if (!ReferenceEquals(issues[i], issue))
            {
                continue;
            }

            var ordinal = _issues[i];
            if (ordinal == 0)
            {
                node = Document.Document;
                return true;
            }

            return _source.TryGetElement(ordinal, out node);
        }

        node = default;
        return false;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A node of a valid atomic type that the schema provider of the validator resolves, named or anonymous, is annotated by the handle of
    /// that type; an anonymous list or union type, and a complex type, keep the built-in data model type.
    /// </remarks>
    public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
    {
        if (_source.TryGetAnnotation(node.Node, out var annotation))
        {
            type = annotation.DataModelType;
            if (
                _provider is XsdXPathSchemaProvider provider
                && annotation.Validity == XsdValidity.Valid
                && annotation.TypeDefinition is SimpleTypeDefinition { Variety: DatatypeVariety.Atomic } definition
                && provider.TryGetHandle(definition, out var id)
            )
            {
                type = id;
            }

            return true;
        }

        type = node.TypeAnnotation;
        return false;
    }

    /// <inheritdoc />
    bool IXdmNodeTypeSource.TryGetComplexType(in XPathNode node, out IXdmComplexTypeView? view)
    {
        view = null;
        return _provider is XsdXPathSchemaProvider provider
            && _source.TryGetAnnotation(node.Node, out var annotation)
            && annotation.Validity == XsdValidity.Valid
            && node.Kind == XdmNodeKind.Element
            && annotation.TypeDefinition is ComplexTypeDefinition definition
            && (view = new XsdXPathComplexType(definition, provider)) is not null;
    }

    bool IXdmNodeContentSource.TryGetContent(in XPathNode node, out XdmContentInfo? info)
    {
        info = null;
        return _source.TryGetAnnotation(node.Node, out var annotation)
            && annotation.Validity == XsdValidity.Valid
            && (info = XsdContentInfoFactory.Of(annotation.TypeDefinition)) is not null;
    }

    /// <inheritdoc />
    public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue) =>
        _source.TryGetTypedValues(in node, out typedValue);

    /// <inheritdoc />
    public bool HasTypedValue(in XPathNode node) => _source.HasTypedValue(in node);

    /// <inheritdoc />
    public bool IsNilled(in XPathNode node) => _source.IsNilled(in node);

    /// <summary>Atomizes a sequence of nodes of <see cref="Document"/> the way <c>fn:data</c> does.</summary>
    /// <param name="sequence">The sequence, typically the result of an XPath expression over <see cref="Document"/>.</param>
    /// <returns>The atomic sequence with the typed values of the annotated nodes.</returns>
    internal XdmSequence Data(in XdmSequence sequence) => _source.Data(sequence);
}
