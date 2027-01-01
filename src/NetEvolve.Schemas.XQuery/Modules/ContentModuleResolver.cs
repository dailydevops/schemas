namespace NetEvolve.Schemas.XQuery.Modules;

using System.Collections.Generic;

/// <summary>
/// Serves the text that the <c>content</c> option of <c>fn:load-xquery-module</c> gave (XPath 4.0) as the module of the load. Only the first request, the one of the
/// load itself, is answered with the text; the imports of that module are served by the resolver of the host, when the load is trusted to make any.
/// </summary>
internal sealed class ContentModuleResolver : IXQueryModuleResolver
{
    private readonly IXQueryModuleResolver _host;
    private readonly XQueryModuleSource[] _source;
    private bool _served;

    public ContentModuleResolver(string content, IXQueryModuleResolver host)
    {
        _host = host;
        _source = [new XQueryModuleSource(string.Empty, content)];
    }

    public IReadOnlyList<XQueryModuleSource> Resolve(XQueryModuleRequest request)
    {
        if (_served)
        {
            return _host.Resolve(request);
        }

        _served = true;
        return _source;
    }
}
