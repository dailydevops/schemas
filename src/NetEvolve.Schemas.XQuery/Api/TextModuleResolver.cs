namespace NetEvolve.Schemas.XQuery.Api;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.XQuery.Modules;

/// <summary>Serves the module linker of one compilation from the text based resolver of the host.</summary>
internal sealed class TextModuleResolver : Modules.IXQueryModuleResolver
{
    private readonly IXQueryModuleResolver _resolver;
    private readonly CancellationToken _cancellationToken;

    // One namespace and text is one module, whatever hint led to it.
    private readonly Dictionary<(string Namespace, string Text), XQueryModuleSource> _sources = [];

    public TextModuleResolver(IXQueryModuleResolver resolver, CancellationToken cancellationToken)
    {
        _resolver = resolver;
        _cancellationToken = cancellationToken;
    }

    public IReadOnlyList<XQueryModuleSource> Resolve(XQueryModuleRequest request)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        if (
            !_resolver.TryResolve(request.TargetNamespace, request.LocationHint, _cancellationToken, out var text)
            || text is null
        )
        {
            return Array.Empty<XQueryModuleSource>();
        }

        var key = (request.TargetNamespace, text);
        if (!_sources.TryGetValue(key, out var source))
        {
            source = new XQueryModuleSource(request.LocationHint ?? string.Empty, text);
            _sources.Add(key, source);
        }

        return [source];
    }
}
