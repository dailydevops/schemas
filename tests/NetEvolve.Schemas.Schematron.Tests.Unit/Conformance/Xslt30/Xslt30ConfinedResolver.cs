namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.IO;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>Serves <see langword="file"/> resources below one folder, as streams, and denies everything else.</summary>
internal sealed class Xslt30ConfinedResolver : IXPathResourceResolver
{
    private readonly string _root;

    public Xslt30ConfinedResolver(string root)
    {
        var full = Path.GetFullPath(root);
        _root = full.EndsWith(Path.DirectorySeparatorChar) ? full : full + Path.DirectorySeparatorChar;
    }

    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reference = request.ResolvedUri ?? request.Reference;
        if (!Uri.TryCreate(reference, UriKind.Absolute, out var uri) || !uri.IsFile)
        {
            return ResourceResult.Denied($"Only file resources of the suite are served, not '{reference}'.");
        }

        var path = Path.GetFullPath(uri.LocalPath);
        if (!path.StartsWith(_root, StringComparison.Ordinal))
        {
            return ResourceResult.Denied($"The resource '{reference}' lies outside the suite folder.");
        }

        if (!File.Exists(path))
        {
            return ResourceResult.NotFound($"The resource '{reference}' does not exist.");
        }

        // The result owns the stream and disposes it.
#pragma warning disable CA2000
        return ResourceResult.Found(
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read),
            uri.AbsoluteUri
        );
#pragma warning restore CA2000
    }
}
