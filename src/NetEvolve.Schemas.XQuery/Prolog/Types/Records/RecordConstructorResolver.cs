namespace NetEvolve.Schemas.XQuery.Prolog.Types.Records;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// Resolves the constructor functions of the labeled record types and of the generalized atomic item types in scope: the declared ones of the module and the public ones of the modules it imports. The
/// functions of the module are asked first; a record declaration may not overlap them, which the link checks.
/// </summary>
internal sealed class RecordConstructorResolver : IXPathFunctionResolver
{
    private readonly DeclaredTypes _types;
    private readonly IXPathFunctionResolver? _inner;

    private RecordConstructorResolver(DeclaredTypes types, IXPathFunctionResolver? inner)
    {
        _types = types;
        _inner = inner;
    }

    /// <summary>Adds the record constructors of a module to a function resolver.</summary>
    /// <param name="types">The type table of the module, <see langword="null"/> when the module has none.</param>
    /// <param name="inner">The resolver of the functions of the module, <see langword="null"/> for none.</param>
    /// <returns>The resolver, <paramref name="inner"/> when the module has no table.</returns>
    public static IXPathFunctionResolver? Wrap(DeclaredTypes? types, IXPathFunctionResolver? inner) =>
        types is null ? inner : new RecordConstructorResolver(types, inner);

    /// <inheritdoc/>
    public bool TryResolve(XPathQName name, int arity, out XPathHostFunction? function)
    {
        if (_inner is not null && _inner.TryResolve(name, arity, out function))
        {
            return true;
        }

        if (_types.TryGetConstructor(name, arity, out var constructor))
        {
            function = constructor;
            return true;
        }

        if (_types.TryGetAtomicConstructor(name, arity, out var atomic))
        {
            function = atomic;
            return true;
        }

        // The constructor function of a generalized atomic type takes the context value when its argument is left out (XQuery 4.0).
        if (arity == 0 && _types.TryGetAtomicConstructor(name, 1, out var single))
        {
            function = new ContextConstructorFunction(single);
            return true;
        }

        function = null;
        return false;
    }
}
