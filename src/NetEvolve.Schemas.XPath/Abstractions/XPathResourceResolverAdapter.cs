namespace NetEvolve.Schemas.XPath.Abstractions;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Resources;

/// <summary>Wraps a core resolver into the XPath marker; Schematron and Xsd use it to hand their resolver to XPath.</summary>
internal class XPathResourceResolverAdapter(IResourceResolver inner) : IXPathResourceResolver
{
    /// <summary>Wraps a resolver.</summary>
    /// <param name="resolver">The core resolver, <see langword="null"/> for none.</param>
    /// <returns>The resolver itself when it already is the marker, the adapter otherwise, <see langword="null"/> for none.</returns>
    internal static IXPathResourceResolver? Wrap(IResourceResolver? resolver) =>
        resolver switch
        {
            null => null,
            IXPathResourceResolver marked => marked,
            ICollectionResourceResolver collections => new CollectionAdapter(collections),
            _ => new XPathResourceResolverAdapter(resolver),
        };

    /// <inheritdoc />
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
        inner.Resolve(in request, cancellationToken);

    /// <summary>Forwards the collection seam too, so a wrapped resolver that lists collections keeps doing so.</summary>
    private sealed class CollectionAdapter(ICollectionResourceResolver inner)
        : XPathResourceResolverAdapter(inner),
            ICollectionResourceResolver
    {
        public IReadOnlyList<string>? ResolveCollection(
            in ResourceRequest request,
            CancellationToken cancellationToken
        ) => inner.ResolveCollection(in request, cancellationToken);
    }
}
