namespace NetEvolve.Schemas.XPath.Functions.Regex;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The base of <c>fn:matches</c>, <c>fn:replace</c>, and <c>fn:tokenize</c>: a regex function whose pattern and flags are the last
/// arguments and that can run with operations compiled ahead of the call, as a call with literal pattern and flags does.
/// </summary>
internal abstract class BoundRegexFunction : RegexFunction
{
    /// <summary>Initializes a new instance of the <see cref="BoundRegexFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments.</param>
    /// <param name="parameters">The declared parameter types.</param>
    /// <param name="cache">The cache of the compiled patterns.</param>
    /// <param name="versions">The language versions of this registration; a registration without XPath 2.0 accepts the flag <c>q</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/>, <paramref name="parameters"/>, or <paramref name="cache"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="localName"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The arity range is invalid, or the number of parameter types lies outside it.</exception>
    protected BoundRegexFunction(
        string localName,
        int minArity,
        int maxArity,
        IReadOnlyList<XPathParameterType> parameters,
        PatternCache cache,
        XPathVersionMask versions = XPathVersionMask.All
    )
        : base(localName, minArity, maxArity, parameters, cache, versions) { }

    /// <inheritdoc />
    public sealed override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) =>
        HasPattern(invocation.Arguments)
            ? InvokeBound(ref invocation, Compile(invocation.Arguments, MaxArity - 1))
            : InvokeWithoutPattern(ref invocation);

    /// <summary>Gets whether a call has a pattern to compile; <see langword="false"/> only for the empty sequence as the pattern of <c>fn:tokenize</c> under XPath 4.0.</summary>
    /// <param name="arguments">The converted arguments of the call.</param>
    /// <returns><see langword="true"/> when the call compiles its pattern.</returns>
    internal virtual bool HasPattern(ReadOnlySpan<XdmSequence> arguments) => true;

    /// <summary>Runs a call whose pattern is the empty sequence.</summary>
    /// <param name="invocation">The call.</param>
    /// <returns>The status.</returns>
    /// <exception cref="InvalidOperationException">The function has no such form.</exception>
    internal virtual XPathEvaluationStatus InvokeWithoutPattern(ref XPathFunctionCall invocation) =>
        throw new InvalidOperationException("The function always has a pattern.");

    /// <summary>Runs the function with the operations of the pattern already compiled; the pattern and flag arguments are not read.</summary>
    /// <param name="invocation">The call.</param>
    /// <param name="operations">The operations of the pattern and flags of the call.</param>
    /// <returns>The status.</returns>
    internal abstract XPathEvaluationStatus InvokeBound(ref XPathFunctionCall invocation, RegexOperations operations);

    /// <summary>Converts the arguments in place as <see cref="XPathFunction.CallOwned"/> does and runs the function with the operations of the pattern already compiled.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="arguments">The arguments as evaluated; every slot is replaced by its converted value.</param>
    /// <param name="operations">The operations of the pattern and flags of the call.</param>
    /// <returns>The result.</returns>
    /// <exception cref="XPathException">An argument does not match its type (XPTY0004) or cannot be cast (FORG0001), or the function reports an error.</exception>
    internal XdmSequence CallBound(
        XPathEvaluationContext context,
        Span<XdmSequence> arguments,
        RegexOperations operations
    )
    {
        for (var i = 0; i < arguments.Length; i++)
        {
            arguments[i] = FunctionConversion.Convert(
                arguments[i],
                ParameterTypeAt(i),
                context.Annotations,
                context.Limits,
                context
            );
        }

        var call = new XPathFunctionCall(context, arguments);
        return InvokeBound(ref call, operations) == XPathEvaluationStatus.Ok
            ? call.Result
            : throw new XPathException(call.Diagnostic);
    }
}
