namespace NetEvolve.Schemas.XQuery.Compilation;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Delta3;

/// <summary>The span of an evaluation in which the loader of the program is the module provider of the context; it gives the previous provider back.</summary>
internal readonly struct ModuleLoadingScope : IDisposable
{
    private readonly XPathEvaluationContext? _context;
    private readonly IXQueryModuleProvider? _previous;

    /// <summary>Initializes a new instance of the <see cref="ModuleLoadingScope"/> struct.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="provider">The provider for the span.</param>
    public ModuleLoadingScope(XPathEvaluationContext context, IXQueryModuleProvider provider)
    {
        _context = context;
        _previous = context.ModuleProvider;
        context.ModuleProvider = provider;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_context is { } context)
        {
            context.ModuleProvider = _previous;
        }
    }
}
