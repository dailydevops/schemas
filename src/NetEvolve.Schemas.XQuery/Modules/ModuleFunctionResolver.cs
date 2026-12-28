namespace NetEvolve.Schemas.XQuery.Modules;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XQuery.Prolog.Functions;

/// <summary>The functions that a module sees: its own declarations first, then those of the modules it imports directly.</summary>
internal sealed class ModuleFunctionResolver : IXPathFunctionResolver
{
    private readonly UserFunctions[] _sources;

    /// <summary>Initializes a new instance of the <see cref="ModuleFunctionResolver"/> class.</summary>
    /// <param name="sources">The functions of the module, then those of the modules it imports.</param>
    public ModuleFunctionResolver(UserFunctions[] sources) => _sources = sources;

    /// <inheritdoc/>
    public bool TryResolve(XPathQName name, int arity, out XPathHostFunction? function)
    {
        foreach (var source in _sources)
        {
            if (source.TryResolve(name, arity, out function))
            {
                return true;
            }
        }

        function = null;
        return false;
    }
}
