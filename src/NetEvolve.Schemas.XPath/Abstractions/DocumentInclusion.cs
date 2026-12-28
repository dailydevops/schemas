namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.XInclude;

/// <summary>
/// Expands the <c>xi:include</c> elements of a loaded document for the <c>xinclude</c> option of a document load (#2986, slice 4).
/// </summary>
/// <remarks>
/// Every target is read through the resolver of the context, so a refusal of the resolver is final under every option set. Without
/// <c>trust-external</c> the engine is given a resolver that refuses everything, so a target is never requested; an include that needs
/// no fetch (a pointer into the including document) and the fallback of an include still work. Each fetch counts against the request
/// limit of the pool as well as against the limit of the engine, and an options-aware resolver receives the options of the load.
/// </remarks>
internal static class DocumentInclusion
{
    // The engine reports a problem under the code of its host; a load that fails has no diagnostic of its own, so one code serves all.
    private static readonly XIncludeCodes Codes = new(
        CoreDiagnosticCodes.ResourceDenied,
        CoreDiagnosticCodes.ResourceDenied,
        CoreDiagnosticCodes.ResourceDenied,
        CoreDiagnosticCodes.ResourceDenied,
        CoreDiagnosticCodes.ResourceDenied,
        CoreDiagnosticCodes.ResourceDenied,
        CoreDiagnosticCodes.ResourceDenied
    );

    /// <summary>Expands the includes of a document.</summary>
    /// <returns>The merged tree, or <see langword="null"/> when an include failed.</returns>
    internal static XmlDocumentTree? Expand(
        XmlDocumentTree tree,
        string? systemId,
        IXPathResourceResolver resolver,
        XPathDocumentLoadOptions options,
        int limit,
        Func<bool> reserveRequest
    )
    {
        IResourceResolver effective = options.TrustExternal
            ? new CountingResolver(resolver, options, reserveRequest)
            : DenyAllResourceResolver.Instance;
        var engine = new XIncludeResolver(effective, ValidationLimits.Default.WithMaxExternalResources(limit), Codes);
        var sink = new FirstProblem();

        return
            engine.TryResolve(tree.Document, systemId, sink, CancellationToken.None, out var result)
            && result.Tree is XmlDocumentTree merged
            ? merged
            : null;
    }

    private sealed class FirstProblem : IXIncludeProblemSink
    {
        public void Add(in XIncludeProblem problem) { }
    }

    internal sealed class CountingResolver(
        IXPathResourceResolver inner,
        XPathDocumentLoadOptions options,
        Func<bool> reserveRequest
    ) : IResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!reserveRequest())
            {
                return ResourceResult.Denied("The limit of external resources is reached.");
            }

            return inner is IXPathOptionsAwareResourceResolver aware
                ? aware.Resolve(in request, options, cancellationToken)
                : inner.Resolve(in request, cancellationToken);
        }
    }
}
