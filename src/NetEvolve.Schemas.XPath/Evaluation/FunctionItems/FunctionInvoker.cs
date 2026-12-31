namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The shared steps of every call of a function item: reading the function from a value, checking the arity, and bounding the depth of
/// nested calls. A function item can call itself, so the depth of the calls is bounded by the recursion depth limit of the context, and the levels of the calls together with the depth of their bodies are bounded by a multiple of it.
/// </summary>
internal static class FunctionInvoker
{
    /// <summary>Reads the function from the value of the function expression of a dynamic call.</summary>
    /// <param name="value">The value.</param>
    /// <param name="location">The location reported for the error.</param>
    /// <returns>The function.</returns>
    /// <exception cref="XPathException">The value is not exactly one function item (XPTY0004).</exception>
    public static XdmFunction Require(in XdmSequence value, in SourceSpan location)
    {
        // XPath 4.0, Coercion Rules: a JNode is no function, so it is replaced by its value.
        var target = value;
        while (target.Count == 1 && target[0].TryGetJNode(out var jnode))
        {
            target = jnode.Value;
        }

        if (target.Count == 1 && target[0].TryGetFunction(out var function))
        {
            return function!;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, location.Offset, location.Length);
    }

    /// <summary>
    /// Reads the functions from the value of the function expression of a dynamic call under XPath 4.0, where the target can be a
    /// sequence of function items, or the empty sequence.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="location">The location reported for the error.</param>
    /// <returns>The functions in order; none for the empty sequence.</returns>
    /// <exception cref="XPathException">An item is no function item (XPTY0004).</exception>
    public static List<XdmFunction> RequireAll(in XdmSequence value, in SourceSpan location)
    {
        var functions = new List<XdmFunction>(value.Count);
        Collect(value, location, functions);
        return functions;
    }

    private static void Collect(in XdmSequence value, in SourceSpan location, List<XdmFunction> functions)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        for (var i = 0; i < value.Count; i++)
        {
            var item = value[i];
            if (item.TryGetJNode(out var jnode))
            {
                // XPath 4.0, Coercion Rules: a JNode is no function, so it is replaced by the items of its value.
                Collect(jnode.Value, location, functions);
            }
            else if (item.TryGetFunction(out var function))
            {
                functions.Add(function!);
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, location.Offset, location.Length);
            }
        }
    }

    /// <summary>Calls a function item.</summary>
    /// <param name="function">The function.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The location reported for an error of the call itself.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> or <paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">The number of arguments is not the arity (XPTY0004), the calls are nested deeper than the recursion depth limit or their bodies take too many levels, or the function raises an error.</exception>
    public static XdmSequence Call(
        XdmFunction function,
        XPathEvaluationContext context,
        ReadOnlySpan<XdmSequence> arguments,
        in SourceSpan location
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(context);

        if (arguments.Length != function.Arity)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, location.Offset, location.Length);
        }

        context.Charge(1);
        var depth = ++context.CallDepth;
        var cost = 1L + function.BodyDepth;
        context.FrameDepth += cost;
        try
        {
            context.Limits.ThrowIfTooDeep(depth, location);
            context.Limits.ThrowIfTooManyFrames(context.FrameDepth, location);
            return function.Invoke(context, arguments);
        }
        finally
        {
            context.CallDepth--;
            context.FrameDepth -= cost;
        }
    }
}
