namespace NetEvolve.Schemas.XPath.Context;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The static-analysis seam for functions that are neither built in nor host functions of the static context: a host language
/// package resolves its user-defined functions here (XQuery 1.0, 2.2.3, in-scope functions).
/// </summary>
/// <remarks>
/// The resolver is asked only after the host layers of the static context found nothing, and never for a name and arity that the
/// built-in catalog defines, so it cannot shadow a built-in function. The function it returns carries the signature (name, arity
/// range, declared parameters, and result type); its <see cref="XPathHostFunction.Invoke"/> may bind the body late, after the
/// compilation, because the call node reads it only when it evaluates. An implementation is thread-safe and answers the same way
/// for the same name and arity for the lifetime of the static context.
/// </remarks>
internal interface IXPathFunctionResolver
{
    /// <summary>Resolves a function by its expanded name and the number of arguments.</summary>
    /// <param name="name">The expanded name; an unprefixed name is already in the default function namespace.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="function">The function, <see langword="null"/> when there is none.</param>
    /// <returns><see langword="true"/> when the resolver defines a function of that name and arity.</returns>
    bool TryResolve(XPathQName name, int arity, out XPathHostFunction? function);
}
