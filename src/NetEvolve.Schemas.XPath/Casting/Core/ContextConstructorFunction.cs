namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The zero-argument form of a constructor function (XPath 4.0): <c>xs:T($value as xs:anyAtomicType? := .)</c> called without an
/// argument takes the context value for it. The context value goes through the same conversion as an explicit argument, because the
/// wrapped function converts it.
/// </summary>
/// <remarks>The context value is the empty sequence for a pipeline over no item, which gives the empty sequence; an absent focus is XPDY0002.</remarks>
internal sealed class ContextConstructorFunction : XPathFunction
{
    private readonly XPathFunction _inner;

    /// <summary>Initializes a new instance of the <see cref="ContextConstructorFunction"/> class.</summary>
    /// <param name="inner">The one-argument constructor function that receives the context value.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="inner"/> is <see langword="null"/>.</exception>
    public ContextConstructorFunction(XPathFunction inner)
        : base(Required(inner).Name, 0, 0, []) => _inner = inner;

    /// <summary>Gets the one-argument constructor function that receives the context value.</summary>
    public XPathFunction Inner => _inner;

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <summary>Binds the wrapped function to the static context of a function item, a named reference or <c>fn:function-lookup</c>, or of a call.</summary>
    /// <param name="statics">The static context.</param>
    /// <returns>A copy over the bound constructor function, or this function when the wrapped one needs no binding.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="statics"/> is <see langword="null"/>.</exception>
    public ContextConstructorFunction BindTo(XPathStaticContext statics)
    {
        ArgumentNullException.ThrowIfNull(statics);

        XPathFunction? bound = _inner switch
        {
            ConstructorFunction constructor => constructor.BindTo(statics),
            TypedConstructorFunction typed => typed.BindTo(statics),
            _ => null,
        };
        if (bound is null || ReferenceEquals(bound, _inner))
        {
            return this;
        }

        var rebound = new ContextConstructorFunction(bound);
        rebound.CopyDeclarationsFrom(this);
        return rebound;
    }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var value = invocation.Context.ContextValue ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
        invocation.Result = _inner.Call(invocation.Context, [value]);
        return XPathEvaluationStatus.Ok;
    }

    private static XPathFunction Required(XPathFunction inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        return inner;
    }
}
