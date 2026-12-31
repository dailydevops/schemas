namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Reads the annotations that copied nodes kept (see <see cref="CopiedAnnotationMap"/>) and leaves every other node to the source
/// that the context would use without them.
/// </summary>
internal sealed class CopiedAnnotationSource : IXdmTypeAnnotationSource, IXdmNodeContentSource, IXdmNodeTypeSource
{
    private readonly System.Func<IXdmTypeAnnotationSource> _inner;

    internal CopiedAnnotationSource(System.Func<IXdmTypeAnnotationSource> inner) => _inner = inner;

    /// <inheritdoc />
    /// <remarks>A copy has no entry in the schema of the tree it came from, so it has no content description.</remarks>
    public bool TryGetContent(in XPathNode node, out XdmContentInfo? info)
    {
        info = null;
        return !CopiedAnnotationMap.TryGet(in node, out _)
            && _inner() is IXdmNodeContentSource source
            && source.TryGetContent(in node, out info);
    }

    /// <inheritdoc />
    public bool TryGetComplexType(in XPathNode node, out IXdmComplexTypeView? view)
    {
        view = null;
        return !CopiedAnnotationMap.TryGet(in node, out _)
            && _inner() is IXdmNodeTypeSource source
            && source.TryGetComplexType(in node, out view);
    }

    /// <inheritdoc />
    public XdmTypeId GetTypeAnnotation(in XPathNode node) =>
        CopiedAnnotationMap.TryGet(in node, out var copy) ? copy.Type : _inner().GetTypeAnnotation(in node);

    /// <inheritdoc />
    public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
    {
        if (CopiedAnnotationMap.TryGet(in node, out var copy))
        {
            if (copy.Values is { Count: 1 } single)
            {
                typedValue = single[0];
                return true;
            }

            typedValue = default;
            return false;
        }

        return _inner().TryGetTypedValue(in node, out typedValue);
    }

    /// <inheritdoc />
    public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
    {
        if (CopiedAnnotationMap.TryGet(in node, out var copy))
        {
            values = copy.Values ?? XdmSequence.Empty;
            return copy.Values is not null;
        }

        return _inner().TryGetTypedValues(in node, out values);
    }

    /// <inheritdoc />
    public bool HasTypedValue(in XPathNode node) =>
        CopiedAnnotationMap.TryGet(in node, out var copy) ? copy.HasTypedValue : _inner().HasTypedValue(in node);

    /// <inheritdoc />
    public bool IsNilled(in XPathNode node) =>
        CopiedAnnotationMap.TryGet(in node, out var copy) ? copy.Nilled : _inner().IsNilled(in node);
}
