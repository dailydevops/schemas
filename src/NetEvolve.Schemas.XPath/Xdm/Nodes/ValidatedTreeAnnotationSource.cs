namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The annotation source of a context that holds a document validator: the types of a validated document belong to its tree, so every
/// context of a run reads them. The typed document of the context takes precedence for the nodes it annotates; every other node keeps
/// the source that the context has without a validator.
/// </summary>
internal sealed class ValidatedTreeAnnotationSource
    : IXdmTypeAnnotationSource,
        IXdmNodeContentSource,
        IXdmNodeTypeSource
{
    private static readonly ConditionalWeakTable<XmlTree, IXdmTypeAnnotationSource> Trees = new();

    private readonly XPathEvaluationContext _context;

    internal ValidatedTreeAnnotationSource(XPathEvaluationContext context) => _context = context;

    /// <summary>Registers the types of a validated tree; the first registration of a tree stays.</summary>
    /// <param name="validated">The validated document.</param>
    internal static void Register(XPathValidatedDocument validated) =>
        _ = Trees.GetValue(validated.Document, _ => new TypedDocumentAnnotationSource(validated.Types));

    /// <summary>Gets the typed document that was registered for the tree of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="document">The typed document of the tree.</param>
    /// <returns><see langword="true"/> when the tree of the node is a validated tree.</returns>
    internal static bool TryGetTypedDocument(in XPathNode node, out IXPathTypedDocument? document)
    {
        if (
            node.Tree is { } tree
            && Trees.TryGetValue(tree, out var source)
            && source is TypedDocumentAnnotationSource typed
        )
        {
            document = typed.Document;
            return true;
        }

        document = null;
        return false;
    }

    /// <inheritdoc />
    public XdmTypeId GetTypeAnnotation(in XPathNode node) => SourceOf(in node).GetTypeAnnotation(in node);

    /// <inheritdoc />
    public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue) =>
        SourceOf(in node).TryGetTypedValue(in node, out typedValue);

    /// <inheritdoc />
    public bool TryGetTypedValues(in XPathNode node, out XdmSequence values) =>
        SourceOf(in node).TryGetTypedValues(in node, out values);

    /// <inheritdoc />
    public bool HasTypedValue(in XPathNode node) => SourceOf(in node).HasTypedValue(in node);

    /// <inheritdoc />
    public bool IsNilled(in XPathNode node) => SourceOf(in node).IsNilled(in node);

    /// <inheritdoc />
    public bool TryGetContent(in XPathNode node, out XdmContentInfo? info)
    {
        info = null;
        return SourceOf(in node) is IXdmNodeContentSource source && source.TryGetContent(in node, out info);
    }

    /// <inheritdoc />
    public bool TryGetComplexType(in XPathNode node, out IXdmComplexTypeView? view)
    {
        view = null;
        return SourceOf(in node) is IXdmNodeTypeSource source && source.TryGetComplexType(in node, out view);
    }

    private IXdmTypeAnnotationSource SourceOf(in XPathNode node) =>
        _context.TypedDocument?.TryGetTypeAnnotation(in node, out _) != true
        && node.Tree is { } tree
        && Trees.TryGetValue(tree, out var source)
            ? source
            : _context.UnvalidatedAnnotations;
}
