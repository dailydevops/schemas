namespace NetEvolve.Schemas.XPath.Functions.Arrays;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The callbacks of the map and array functions that Functions and Operators 4.0 adds. The draft coerces a callback to the declared
/// function type, so a function item with fewer parameters than the type declares is accepted and the arguments that it does not declare
/// are dropped; a function item with more parameters is XPTY0004. A map and an array are function items of arity one.
/// </summary>
internal static class Callbacks
{
    private static readonly XPathParameterType OptionalBoolean = new(XPathItemType.Boolean, Occurrence.ZeroOrOne);

    /// <summary>Reads a function item argument whose arity is at most <paramref name="maxArity"/>.</summary>
    /// <param name="argument">The argument.</param>
    /// <param name="maxArity">The number of parameters that the declared type has.</param>
    /// <returns>The function.</returns>
    /// <exception cref="XPathException">The argument is not exactly one function item of that arity or lower (XPTY0004).</exception>
    public static XdmFunction Require(in XdmSequence argument, int maxArity) =>
        argument.Count == 1 && argument[0].TryGetFunction(out var function) && function!.Arity <= maxArity
            ? function
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    /// <summary>Calls a callback with the leading arguments that it declares.</summary>
    /// <param name="function">The callback.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="arguments">The arguments of the declared type; the callback takes as many of them as its arity.</param>
    /// <returns>The result.</returns>
    public static XdmSequence Call(XdmFunction function, XPathEvaluationContext context, XdmSequence[] arguments) =>
        FunctionInvoker.Call(function, context, arguments.AsSpan(0, function.Arity), default);

    /// <summary>
    /// Reads the result of a predicate callback: one <c>xs:boolean</c>, or the empty sequence, which counts as false. Any other result is coerced to
    /// <c>xs:boolean?</c> by the function conversion rules, so an element or an array is atomized and an <c>xs:untypedAtomic</c> value is cast.
    /// </summary>
    /// <param name="verdict">The result.</param>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The truth value.</returns>
    /// <exception cref="XPathException">The result cannot be coerced to <c>xs:boolean?</c> (XPTY0004, FORG0001).</exception>
    public static bool Truth(in XdmSequence verdict, XPathEvaluationContext context)
    {
        if (verdict.Count == 1 && verdict[0].TryGetBoolean(out var value))
        {
            return value;
        }

        if (verdict.Count == 0)
        {
            return false;
        }

        var converted = FunctionConversion.Convert(
            in verdict,
            OptionalBoolean,
            context.Annotations,
            context.Limits,
            context
        );
        return converted.Count == 1 && converted[0].TryGetBoolean(out var coerced)
            ? coerced
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
