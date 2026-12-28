namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.XQuery.Modules;

/// <summary>A resolver over synthetic module text: it serves by location hint, or by target namespace for a request without a hint, and records every request.</summary>
internal sealed class InMemoryModuleResolver : IXQueryModuleResolver
{
    private readonly Dictionary<string, XQueryModuleSource> _byHint = new(System.StringComparer.Ordinal);
    private readonly Dictionary<string, List<XQueryModuleSource>> _byNamespace = new(System.StringComparer.Ordinal);

    public List<XQueryModuleRequest> Requests { get; } = [];

    /// <summary>Serves a module for a location hint and, when it has none, for its target namespace.</summary>
    public InMemoryModuleResolver Add(string targetNamespace, string location, string text, bool byHint = true)
    {
        var source = new XQueryModuleSource(location, text);
        if (byHint)
        {
            _byHint[location] = source;
        }

        if (!_byNamespace.TryGetValue(targetNamespace, out var list))
        {
            list = [];
            _byNamespace.Add(targetNamespace, list);
        }

        list.Add(source);
        return this;
    }

    public IReadOnlyList<XQueryModuleSource> Resolve(XQueryModuleRequest request)
    {
        Requests.Add(request);
        if (request.LocationHint is { } hint)
        {
            return _byHint.TryGetValue(hint, out var byHint) ? [byHint] : [];
        }

        return _byNamespace.TryGetValue(request.TargetNamespace, out var list) ? list : [];
    }
}
