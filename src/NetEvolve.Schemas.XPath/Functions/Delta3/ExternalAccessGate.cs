namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// The only way that <c>fn:parse-xml</c> reaches the resolver of the host under XPath 4.0: every request of the parser, the DTD validator,
/// and the XInclude engine passes it, and it hands the request on only when external access is trusted. Otherwise the resolver is not asked
/// at all; the gate remembers the refusal, so the caller can tell a document that needs an external resource (FODC0016) from one that is broken.
/// </summary>
/// <remarks>
/// External access is trusted when the option <c>trust-external</c> is set and, for the external subset and the entities, the host has
/// set <see cref="Context.XPathEvaluationContext.AllowExternalEntities"/> as well, so an expression cannot widen the policy of the host.
/// Even then the resolver decides about every URI, and every request counts against the limit of external resources of the evaluation.
/// </remarks>
internal sealed class ExternalAccessGate(
    IXPathResourceResolver? inner,
    XPathDocumentLoadOptions options,
    bool trusted,
    Func<bool> reserveRequest
) : IXPathResourceResolver
{
    /// <summary>Gets a value indicating whether a request was refused because external access is not trusted, or there is no resolver.</summary>
    internal bool Refused { get; private set; }

    /// <inheritdoc />
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!trusted || inner is null)
        {
            Refused = true;
            return ResourceResult.Denied("External resources are not trusted.");
        }

        if (!reserveRequest())
        {
            return ResourceResult.Denied("The limit of external resources is reached.");
        }

        return inner is IXPathOptionsAwareResourceResolver aware
            ? aware.Resolve(in request, options, cancellationToken)
            : inner.Resolve(in request, cancellationToken);
    }
}
