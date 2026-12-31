namespace NetEvolve.Schemas.XPath.Functions.HigherOrder;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The bodies of the higher-order functions (Functions and Operators 3.1, 16): the callbacks go through
/// <see cref="FunctionInvoker"/>, the dynamic call path, with one argument buffer per call of the function and no delegate or closure per
/// item. Every callback is checked for its arity before the first item, so a callback of the wrong arity is XPTY0004 even for an empty input.
/// </summary>
/// <remarks>
/// Limitations: <c>fn:sort</c> orders by the value comparison operators of the repository, with the codepoint collation as the only
/// collation (resolved through the collations of the static context), like <c>array:sort</c>; a key that is not comparable with another
/// key is XPTY0004. The collations other than codepoint wait for DEF-43 (#55).
/// </remarks>
internal static class HigherOrderBodies
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    private static readonly XPathParameterType OneBoolean = new(XPathItemType.Boolean, Occurrence.ExactlyOne);

    /// <summary><c>fn:for-each</c>: the concatenation of the results of a function over the items.</summary>
    /// <exception cref="XPathException">The action is no function item of arity one (XPTY0004), or the result is too large.</exception>
    public static XPathEvaluationStatus ForEach(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var action = FunctionAt(invocation.Arguments, 1, 1);
        var call = new XdmSequence[1];
        var results = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, NoLocation);
        try
        {
            for (var i = 0; i < input.Count; i++)
            {
                call[0] = XdmSequence.Create(input[i]);
                results.AddRange(Call(action, invocation.Context, call));
            }

            invocation.Result = results.ToSequence();
        }
        finally
        {
            results.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:filter</c>: the items for which a function gives <see langword="true"/>.</summary>
    /// <exception cref="XPathException">The function does not give one <c>xs:boolean</c> (XPTY0004).</exception>
    public static XPathEvaluationStatus Filter(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var test = FunctionAt(invocation.Arguments, 1, 1);
        var call = new XdmSequence[1];
        var kept = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, NoLocation);
        try
        {
            for (var i = 0; i < input.Count; i++)
            {
                call[0] = XdmSequence.Create(input[i]);
                var verdict = Call(test, invocation.Context, call);

                // The result of the callback is coerced to xs:boolean (the function conversion rules): a node or an array is atomized and an
                // xs:untypedAtomic value is cast, so an inline function without a declared result type may return an element.
                var converted = FunctionConversion.Convert(
                    in verdict,
                    OneBoolean,
                    invocation.Context.Annotations,
                    invocation.Context.Limits,
                    invocation.Context
                );
                if (converted.Count != 1 || !converted[0].TryGetBoolean(out var keep))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                if (keep)
                {
                    kept.Add(input[i]);
                }
            }

            invocation.Result = kept.ToSequence();
        }
        finally
        {
            kept.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:fold-left</c>: the items folded from the first to the last with <c>f(accumulator, item)</c>.</summary>
    public static XPathEvaluationStatus FoldLeft(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var accumulator = invocation.Arguments[1];
        var function = FunctionAt(invocation.Arguments, 2, 2);
        var call = new XdmSequence[2];
        for (var i = 0; i < input.Count; i++)
        {
            call[0] = accumulator;
            call[1] = XdmSequence.Create(input[i]);
            accumulator = Call(function, invocation.Context, call);
        }

        invocation.Result = accumulator;
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:fold-right</c>: the items folded from the last to the first with <c>f(item, accumulator)</c>.</summary>
    public static XPathEvaluationStatus FoldRight(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var accumulator = invocation.Arguments[1];
        var function = FunctionAt(invocation.Arguments, 2, 2);
        var call = new XdmSequence[2];
        for (var i = input.Count - 1; i >= 0; i--)
        {
            call[0] = XdmSequence.Create(input[i]);
            call[1] = accumulator;
            accumulator = Call(function, invocation.Context, call);
        }

        invocation.Result = accumulator;
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:for-each-pair</c>: the concatenation of the results of a function over the items of two sequences, as far as the shorter one goes.</summary>
    public static XPathEvaluationStatus ForEachPair(ref XPathFunctionCall invocation)
    {
        var first = invocation.Arguments[0];
        var second = invocation.Arguments[1];
        var action = FunctionAt(invocation.Arguments, 2, 2);
        var call = new XdmSequence[2];
        var results = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, NoLocation);
        try
        {
            var count = Math.Min(first.Count, second.Count);
            for (var i = 0; i < count; i++)
            {
                call[0] = XdmSequence.Create(first[i]);
                call[1] = XdmSequence.Create(second[i]);
                results.AddRange(Call(action, invocation.Context, call));
            }

            invocation.Result = results.ToSequence();
        }
        finally
        {
            results.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:sort</c>: the items in ascending order of their keys; the sort is stable, the key function is called once per item, and the input is unchanged.</summary>
    /// <exception cref="XPathException">The collation is not registered (FOCH0002), the key function is no function item of arity one, or two keys cannot be compared (XPTY0004).</exception>
    public static XPathEvaluationStatus Sort(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var input = arguments[0];
        var collation = invocation.Collations.Resolve(arguments, 1);
        var key = arguments.Length > 2 ? FunctionAt(arguments, 2, 1) : null;
        var call = new XdmSequence[1];
        var keys = new XdmSequence[input.Count];
        for (var i = 0; i < keys.Length; i++)
        {
            var item = XdmSequence.Create(input[i]);
            call[0] = item;
            keys[i] = XPathAtomization.Atomize(
                key is null ? item : Call(key, invocation.Context, call),
                invocation.Context.Annotations
            );
        }

        var order = new int[keys.Length];
        for (var i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        ArrayBodies.MergeSort(
            order,
            new int[order.Length],
            0,
            order.Length,
            new ArrayBodies.KeyComparer(keys, invocation.Context, collation)
        );
        var sorted = new XdmItem[order.Length];
        for (var i = 0; i < sorted.Length; i++)
        {
            sorted[i] = input[order[i]];
        }

        invocation.Result = XdmSequence.Create(sorted);
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:apply</c>: the call of a function with the members of an array as its arguments.</summary>
    /// <exception cref="XPathException">The first argument is no function item or the second no array (XPTY0004), or the size of the array is not the arity of the function (FOAP0001).</exception>
    public static XPathEvaluationStatus Apply(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var function = arguments[0][0].TryGetFunction(out var candidate)
            ? candidate!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        var array = XdmArray.TryGet(arguments[1][0], out var members)
            ? members!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        if (array.Size != function.Arity)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOAP0001);
        }

        var call = new XdmSequence[array.Size];
        array.CopyTo(call, 0);
        invocation.Result = Call(function, invocation.Context, call);
        return XPathEvaluationStatus.Ok;
    }

    private static XdmFunction FunctionAt(ReadOnlySpan<XdmSequence> arguments, int index, int arity) =>
        arguments[index][0].TryGetFunction(out var function) && function!.Arity == arity
            ? function
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    private static XdmSequence Call(XdmFunction function, XPathEvaluationContext context, XdmSequence[] arguments) =>
        FunctionInvoker.Call(function, context, arguments, default);
}
