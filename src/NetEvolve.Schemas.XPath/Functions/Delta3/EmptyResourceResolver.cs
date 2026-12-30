namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;

/// <summary>Serves an empty text for every request and never reaches a host: a parse that only has to see the document type declaration reads through it.</summary>
internal sealed class EmptyResourceResolver : IResourceResolver
{
    /// <summary>Gets the instance.</summary>
    internal static EmptyResourceResolver Instance { get; } = new();

    private EmptyResourceResolver() { }

    /// <inheritdoc />
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
        ResourceResult.Found(ReadOnlyMemory<byte>.Empty, request.ResolvedUri);
}
