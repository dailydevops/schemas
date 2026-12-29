namespace NetEvolve.Schemas.XQuery.Modules;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XQuery.Prolog.Functions;

/// <summary>The functions that a module sees: its own declarations first, then the public ones of the modules it imports directly.</summary>
internal sealed class ModuleFunctionResolver : IXPathFunctionResolver
{
    private readonly UserFunctions? _own;
    private readonly UserFunctions[] _imported;

    /// <summary>Initializes a new instance of the <see cref="ModuleFunctionResolver"/> class.</summary>
    /// <param name="own">The functions of the module, <see langword="null"/> when it declares none.</param>
    /// <param name="imported">The functions of the modules it imports.</param>
    public ModuleFunctionResolver(UserFunctions? own, UserFunctions[] imported)
    {
        _own = own;
        _imported = imported;
    }

    /// <inheritdoc/>
    public bool TryResolve(XPathQName name, int arity, out XPathHostFunction? function)
    {
        if (_own is not null && _own.TryResolve(name, arity, out function))
        {
            return true;
        }

        foreach (var source in _imported)
        {
            if (source.TryResolveImported(name, arity, out function))
            {
                return true;
            }
        }

        function = null;
        return false;
    }
}
