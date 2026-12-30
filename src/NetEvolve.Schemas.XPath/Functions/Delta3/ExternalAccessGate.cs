namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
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
    /// <summary>Gets the options that let a parser or the DTD validator ask a resolver for the external subset and the entities; the resolver is the gate, which decides.</summary>
    /// <param name="resolver">The resolver, normally an <see cref="ExternalAccessGate"/>.</param>
    /// <returns>The options.</returns>
    internal static DtdValidationOptions Access(IResourceResolver resolver) =>
        DtdValidationOptions
            .Default.WithResolver(resolver)
            .WithAllowExternalSubset(true)
            .WithAllowExternalParameterEntities(true)
            .WithAllowExternalGeneralEntities(true);

    /// <summary>Builds the validator of a document against its DTD; it reads the external subset and the entities through the gate only.</summary>
    /// <param name="gate">The gate.</param>
    /// <returns>The validator.</returns>
    internal static IDtdValidator CreateValidator(ExternalAccessGate gate) =>
        SchemaValidator
            .ForDtd()
            .WithAllowExternalSubset(true)
            .WithAllowExternalGeneralEntities(true)
            .WithAllowExternalParameterEntities(true)
            .WithResolver(gate)
            .Build();

    /// <summary>Gets a value indicating whether a request was refused because external access is not trusted, or there is no resolver.</summary>
    internal bool Refused { get; private set; }

    /// <summary>Gets a value indicating whether a request was refused because the limit of external resources is reached.</summary>
    internal bool LimitReached { get; private set; }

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
            LimitReached = true;
            return ResourceResult.Denied("The limit of external resources is reached.");
        }

        return inner is IXPathOptionsAwareResourceResolver aware
            ? aware.Resolve(in request, options, cancellationToken)
            : inner.Resolve(in request, cancellationToken);
    }
}
