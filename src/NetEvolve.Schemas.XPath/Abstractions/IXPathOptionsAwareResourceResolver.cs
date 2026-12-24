namespace NetEvolve.Schemas.XPath.Abstractions;

using System.Threading;
using NetEvolve.Schemas.Resources;

/// <summary>
/// A resolver that wants to see the options of a document load. The engine calls <see cref="Resolve(in ResourceRequest, XPathDocumentLoadOptions, CancellationToken)"/>
/// instead of the plain <c>Resolve</c> for a resource that a document function loads; any other resolver is asked as before. The options
/// do not widen what the resolver may serve: it keeps returning bytes under the same deny-by-default rules.
/// </summary>
/// <remarks>The seam is a separate interface, not a default interface method, so it is identical on <c>netstandard2.0</c> and the later targets.</remarks>
public interface IXPathOptionsAwareResourceResolver : IXPathResourceResolver
{
    /// <summary>Resolves a resource for a document load under its options.</summary>
    /// <param name="request">The request.</param>
    /// <param name="options">The options of the load.</param>
    /// <param name="cancellationToken">The token to cancel the call.</param>
    /// <returns>The result; the caller disposes it.</returns>
    ResourceResult Resolve(
        in ResourceRequest request,
        XPathDocumentLoadOptions options,
        CancellationToken cancellationToken
    );
}
