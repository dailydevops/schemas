namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Adapts a public <see cref="IXPathTypedDocument"/> to the internal annotation slot that atomization and type matching read.</summary>
internal sealed class TypedDocumentAnnotationSource
    : IXdmTypeAnnotationSource,
        IXdmNodeContentSource,
        IXdmNodeTypeSource
{
    private readonly IXPathTypedDocument _document;

    /// <summary>Initializes a new instance of the <see cref="TypedDocumentAnnotationSource"/> class.</summary>
    /// <param name="document">The typed document.</param>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <see langword="null"/>.</exception>
    internal TypedDocumentAnnotationSource(IXPathTypedDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        _document = document;
    }

    /// <summary>Gets the typed document that supplies the annotations.</summary>
    internal IXPathTypedDocument Document => _document;

    /// <inheritdoc />
    public XdmTypeId GetTypeAnnotation(in XPathNode node) =>
        _document.TryGetTypeAnnotation(in node, out var type) ? type : node.TypeAnnotation;

    /// <inheritdoc />
    public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
    {
        if (_document.TryGetTypedValue(in node, out var values) && values.Count == 1)
        {
            typedValue = values[0];
            return true;
        }

        typedValue = default;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
    {
        if (_document.TryGetTypedValue(in node, out values))
        {
            return true;
        }

        values = XdmSequence.Empty;
        return false;
    }

    /// <inheritdoc />
    public bool HasTypedValue(in XPathNode node) => _document.HasTypedValue(in node);

    /// <inheritdoc />
    public bool TryGetContent(in XPathNode node, out XdmContentInfo? info)
    {
        info = null;
        return _document is IXdmNodeContentSource source && source.TryGetContent(in node, out info);
    }

    /// <inheritdoc />
    public bool IsNilled(in XPathNode node) => _document.IsNilled(in node);

    /// <inheritdoc />
    public bool TryGetComplexType(in XPathNode node, out IXdmComplexTypeView? view)
    {
        view = null;
        return _document is IXdmNodeTypeSource source && source.TryGetComplexType(in node, out view);
    }
}
