namespace NetEvolve.Schemas.XPath.Functions.HigherOrder;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The bodies of the higher-order functions of Functions and Operators 4.0 (#50, #2776): the new functions and the XPath 4.0 overloads of
/// the existing ones. A callback is coerced to the declared function type, so a function item with fewer parameters than the type declares is
/// accepted and the arguments that it does not declare are dropped, and one with more parameters is XPTY0004 (<see cref="Callbacks"/>). The
/// XPath 3.1 bodies stay in <see cref="HigherOrderBodies"/> and are not changed.
/// </summary>
/// <remarks>
/// Limitations: <c>fn:transitive-closure</c> works on XNodes and JNodes (slice 5 of #3011), and its parameter is checked in the body. <c>fn:op</c> does not accept <c>but with</c>, because the
/// engine has no record update expression. <c>fn:highest</c> and <c>fn:lowest</c> order by the value comparison operators of the repository,
/// like <c>fn:sort</c>. A loop of <c>fn:while-do</c> or <c>fn:do-until</c> that never ends stops at the work budget of the evaluation context,
/// when the host has set one.
/// </remarks>
internal static class Xpath4HigherOrderBodies
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    /// <summary><c>fn:for-each</c>: the concatenation of the results of <c>$action($item, $pos)</c>.</summary>
    /// <exception cref="XPathException">The action is no function item of arity two or lower (XPTY0004).</exception>
    public static XPathEvaluationStatus ForEach(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var action = Callbacks.Require(invocation.Arguments[1], 2);
        var call = new XdmSequence[2];
        var results = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, NoLocation);
        try
        {
            for (var i = 0; i < input.Count; i++)
            {
                call[0] = XdmSequence.Create(input[i]);
                call[1] = Position(i);
                results.AddRange(Callbacks.Call(action, invocation.Context, call));
            }

            invocation.Result = results.ToSequence();
        }
        finally
        {
            results.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:filter</c>: the items for which <c>$predicate($item, $pos)</c> is true; the empty sequence counts as false.</summary>
    /// <exception cref="XPathException">The predicate is no function item of arity two or lower, or it gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004).</exception>
    public static XPathEvaluationStatus Filter(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var test = Callbacks.Require(invocation.Arguments[1], 2);
        var call = new XdmSequence[2];
        var kept = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, NoLocation);
        try
        {
            for (var i = 0; i < input.Count; i++)
            {
                if (Test(test, invocation.Context, call, input[i], i))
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

    /// <summary><c>fn:fold-left</c>: the items folded from the first to the last; the action may declare fewer than two parameters.</summary>
    public static XPathEvaluationStatus FoldLeft(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var accumulator = invocation.Arguments[1];
        var action = Callbacks.Require(invocation.Arguments[2], 2);
        var call = new XdmSequence[2];
        for (var i = 0; i < input.Count; i++)
        {
            call[0] = accumulator;
            call[1] = XdmSequence.Create(input[i]);
            accumulator = Callbacks.Call(action, invocation.Context, call);
        }

        invocation.Result = accumulator;
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:fold-right</c>: the items folded from the last to the first; the action may declare fewer than two parameters.</summary>
    public static XPathEvaluationStatus FoldRight(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var accumulator = invocation.Arguments[1];
        var action = Callbacks.Require(invocation.Arguments[2], 2);
        var call = new XdmSequence[2];
        for (var i = input.Count - 1; i >= 0; i--)
        {
            call[0] = XdmSequence.Create(input[i]);
            call[1] = accumulator;
            accumulator = Callbacks.Call(action, invocation.Context, call);
        }

        invocation.Result = accumulator;
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:for-each-pair</c>: the concatenation of <c>$action($item1, $item2, $pos)</c> as far as the shorter input goes.</summary>
    public static XPathEvaluationStatus ForEachPair(ref XPathFunctionCall invocation)
    {
        var first = invocation.Arguments[0];
        var second = invocation.Arguments[1];
        var action = Callbacks.Require(invocation.Arguments[2], 3);
        var call = new XdmSequence[3];
        var results = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, NoLocation);
        try
        {
            var count = Math.Min(first.Count, second.Count);
            for (var i = 0; i < count; i++)
            {
                call[0] = XdmSequence.Create(first[i]);
                call[1] = XdmSequence.Create(second[i]);
                call[2] = Position(i);
                results.AddRange(Callbacks.Call(action, invocation.Context, call));
            }

            invocation.Result = results.ToSequence();
        }
        finally
        {
            results.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:sort</c>: as in XPath 3.1, but the key function is optional (the empty sequence is <c>fn:data#1</c>) and may declare no parameter.</summary>
    /// <exception cref="XPathException">The collation is not registered (FOCH0002), the key is no function item of arity one or lower, or two keys cannot be compared (XPTY0004).</exception>
    public static XPathEvaluationStatus Sort(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var input = arguments[0];
        var collation = invocation.Collations.Resolve(arguments, 1);
        var key = arguments.Length > 2 && !arguments[2].IsEmpty ? Callbacks.Require(arguments[2], 1) : null;
        var keys = KeysOf(input, key, invocation.Context, convertUntyped: false);
        var comparer = new ArrayBodies.KeyComparer(keys, invocation.Context, collation, exactNumbers: true);
        invocation.Result = Reordered(input, Xpath4ArrayBodies.SortedOrder(keys.Length, comparer));
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:apply</c>: the call of a function with the leading members of an array; the members beyond the arity are ignored.</summary>
    /// <exception cref="XPathException">The array has fewer members than the function has parameters (FOAP0001), or an argument is no function item or array (XPTY0004).</exception>
    public static XPathEvaluationStatus Apply(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var function = arguments[0][0].TryGetFunction(out var candidate)
            ? candidate!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        var array = XdmArray.TryGet(arguments[1][0], out var members)
            ? members!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        if (array.Size < function.Arity)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOAP0001);
        }

        var call = new XdmSequence[function.Arity];
        for (var i = 0; i < call.Length; i++)
        {
            call[i] = array[i];
        }

        invocation.Result = FunctionInvoker.Call(function, invocation.Context, call, default);
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:while-do</c>: the input, changed by <c>$action($input, $pos)</c> as long as <c>$predicate($input, $pos)</c> is true.</summary>
    /// <exception cref="XPathException">A callback is no function item of arity two or lower, or the predicate gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004), or the work budget is spent.</exception>
    public static XPathEvaluationStatus WhileDo(ref XPathFunctionCall invocation)
    {
        var value = invocation.Arguments[0];
        var predicate = Callbacks.Require(invocation.Arguments[1], 2);
        var action = Callbacks.Require(invocation.Arguments[2], 2);
        var call = new XdmSequence[2];
        for (long pos = 0; ; pos++)
        {
            invocation.Context.Charge(1);
            call[0] = value;
            call[1] = Position(pos);
            if (!Callbacks.Truth(Callbacks.Call(predicate, invocation.Context, call), invocation.Context))
            {
                break;
            }

            call[0] = value;
            call[1] = Position(pos);
            value = Callbacks.Call(action, invocation.Context, call).Materialize();
        }

        invocation.Result = value;
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:do-until</c>: the input, changed by <c>$action($input, $pos)</c> until <c>$predicate($input, $pos)</c> is true; the action runs first.</summary>
    /// <exception cref="XPathException">A callback is no function item of arity two or lower, or the predicate gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004), or the work budget is spent.</exception>
    public static XPathEvaluationStatus DoUntil(ref XPathFunctionCall invocation)
    {
        var value = invocation.Arguments[0];
        var action = Callbacks.Require(invocation.Arguments[1], 2);
        var predicate = Callbacks.Require(invocation.Arguments[2], 2);
        var call = new XdmSequence[2];
        for (long pos = 0; ; pos++)
        {
            invocation.Context.Charge(1);
            call[0] = value;
            call[1] = Position(pos);
            value = Callbacks.Call(action, invocation.Context, call).Materialize();
            call[0] = value;
            call[1] = Position(pos);
            if (Callbacks.Truth(Callbacks.Call(predicate, invocation.Context, call), invocation.Context))
            {
                break;
            }
        }

        invocation.Result = value;
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:every</c>: whether the predicate is true for every item; the default predicate is the effective boolean value.</summary>
    /// <exception cref="XPathException">The predicate is no function item of arity two or lower, or it gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004), or an item has no effective boolean value (FORG0006).</exception>
    public static XPathEvaluationStatus Every(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var test = OptionalPredicate(invocation.Arguments);
        var call = new XdmSequence[2];
        var all = true;
        for (var i = 0; i < input.Count && all; i++)
        {
            all = Holds(test, invocation.Context, call, input[i], i);
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(all));
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:some</c>: whether the predicate is true for some item; the default predicate is the effective boolean value.</summary>
    /// <exception cref="XPathException">The predicate is no function item of arity two or lower, or it gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004), or an item has no effective boolean value (FORG0006).</exception>
    public static XPathEvaluationStatus Some(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var test = OptionalPredicate(invocation.Arguments);
        var call = new XdmSequence[2];
        var any = false;
        for (var i = 0; i < input.Count && !any; i++)
        {
            any = Holds(test, invocation.Context, call, input[i], i);
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(any));
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:index-where</c>: the positions of the items for which the predicate is true.</summary>
    public static XPathEvaluationStatus IndexWhere(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var test = Callbacks.Require(invocation.Arguments[1], 2);
        if (input.IsUnreadLazy)
        {
            // The positions are found as the result is read, so a consumer that needs the first ones does not read the rest of an unbounded source (#3390).
            invocation.Result = CapturedSlots.Lazy(LazyIndexWhere(input, test, invocation.Context), invocation.Context);
            return XPathEvaluationStatus.Ok;
        }

        var call = new XdmSequence[2];
        var positions = new List<XdmItem>();
        for (var i = 0; i < input.Count; i++)
        {
            if (Test(test, invocation.Context, call, input[i], i))
            {
                positions.Add(XdmItem.FromInteger(i + 1));
            }
        }

        invocation.Result = XdmSequence.FromOwnedArray(positions.ToArray());
        return XPathEvaluationStatus.Ok;
    }

    private static IEnumerable<XdmItem> LazyIndexWhere(
        XdmSequence input,
        XdmFunction test,
        XPathEvaluationContext context
    )
    {
        var call = new XdmSequence[2];
        var index = 0;
        using var cursor = input.Open();
        while (cursor.MoveNext())
        {
            if (Test(test, context, call, cursor.Current, index))
            {
                yield return XdmItem.FromInteger(index + 1L);
            }

            index++;
        }
    }

    /// <summary><c>fn:take-while</c>: the items before the first one for which the predicate is not true.</summary>
    public static XPathEvaluationStatus TakeWhile(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        if (!input.IsUnreadLazy)
        {
            var end = FirstFailure(input, invocation.Arguments[1], invocation.Context);
            invocation.Result = Range(input, 0, end);
            return XPathEvaluationStatus.Ok;
        }

        // A cursor pulls an unread lazy input item by item, so the prefix of an unbounded source ends at the first failure (#3390).
        var test = Callbacks.Require(invocation.Arguments[1], 2);
        var call = new XdmSequence[2];
        var taken = new List<XdmItem>();
        using (var cursor = input.Open())
        {
            while (cursor.MoveNext() && Test(test, invocation.Context, call, cursor.Current, taken.Count))
            {
                taken.Add(cursor.Current);
            }
        }

        invocation.Result = XdmSequence.FromOwnedArray(taken.ToArray());
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:drop-while</c>: the items from the first one for which the predicate is not true.</summary>
    public static XPathEvaluationStatus DropWhile(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var start = FirstFailure(input, invocation.Arguments[1], invocation.Context);
        invocation.Result = Range(input, start, input.Count);
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:partition</c>: the input cut into arrays, a new array starting at each item for which <c>$split-when($partition, $item, $pos)</c> is true.</summary>
    /// <exception cref="XPathException">The callback is no function item of arity three or lower, or it gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004).</exception>
    public static XPathEvaluationStatus Partition(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var split = Callbacks.Require(invocation.Arguments[1], 3);
        var call = new XdmSequence[3];
        var partitions = new List<XdmItem>();
        var start = 0;
        for (var i = 1; i < input.Count; i++)
        {
            invocation.Context.Charge(1);
            call[0] = Range(input, start, i);
            call[1] = XdmSequence.Create(input[i]);
            call[2] = Position(i);
            if (Callbacks.Truth(Callbacks.Call(split, invocation.Context, call), invocation.Context))
            {
                partitions.Add(Wrap(input, start, i));
                start = i;
            }
        }

        if (input.Count > 0)
        {
            partitions.Add(Wrap(input, start, input.Count));
        }

        invocation.Result = XdmSequence.FromOwnedArray(partitions.ToArray());
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:scan</c>: the accumulator of a fold after each step, as single-member arrays, the initial value first.</summary>
    /// <exception cref="XPathException">The action is no function item of arity three or lower (XPTY0004).</exception>
    public static XPathEvaluationStatus Scan(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var accumulator = invocation.Arguments[1].Materialize();
        var action = Callbacks.Require(invocation.Arguments[2], 3);
        invocation.Context.Limits.ThrowIfSequenceTooLarge(input.Count + 1L, NoLocation);
        var call = new XdmSequence[3];
        var steps = new XdmItem[input.Count + 1];
        steps[0] = XdmArray.Create([accumulator]).ToItem();
        for (var i = 0; i < input.Count; i++)
        {
            call[0] = accumulator;
            call[1] = XdmSequence.Create(input[i]);
            call[2] = Position(i);
            accumulator = Callbacks.Call(action, invocation.Context, call).Materialize();
            steps[i + 1] = XdmArray.Create([accumulator]).ToItem();
        }

        invocation.Result = XdmSequence.FromOwnedArray(steps);
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:highest</c>: the items whose key is the greatest, in input order; an untyped key counts as a number.</summary>
    public static XPathEvaluationStatus Highest(ref XPathFunctionCall invocation) => Extremum(ref invocation, 1);

    /// <summary><c>fn:lowest</c>: the items whose key is the least, in input order; an untyped key counts as a number.</summary>
    public static XPathEvaluationStatus Lowest(ref XPathFunctionCall invocation) => Extremum(ref invocation, -1);

    /// <summary><c>fn:sort-by</c>: the items ordered by the sort key definitions in major-to-minor order.</summary>
    /// <exception cref="XPathException">A definition is no map or has a field of the wrong type or value, or two keys cannot be compared (XPTY0004), or the collation is not registered (FOCH0002).</exception>
    public static XPathEvaluationStatus SortBy(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var comparer = Xpath4ArrayBodies.SortByComparer(
            invocation.Arguments[1],
            input.Count,
            i => XdmSequence.Create(input[i]),
            invocation.Context,
            invocation.Collations
        );
        invocation.Result = Reordered(input, Xpath4ArrayBodies.SortedOrder(input.Count, comparer));
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:sort-with</c>: the items ordered by the comparators in major-to-minor order.</summary>
    /// <exception cref="XPathException">There is no comparator, a comparator is no function item of arity two or lower, or it gives a value that is not one <c>xs:integer</c> (XPTY0004).</exception>
    public static XPathEvaluationStatus SortWith(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var comparer = Xpath4ArrayBodies.SortWithComparer(
            invocation.Arguments[1],
            input.Count,
            i => XdmSequence.Create(input[i]),
            invocation.Context
        );
        invocation.Result = Reordered(input, Xpath4ArrayBodies.SortedOrder(input.Count, comparer));
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:partial-apply</c>: a function item with the arguments of a map bound by position; keys outside the arity are ignored.</summary>
    /// <exception cref="XPathException">The map has a key that is not an <c>xs:integer</c>, or an argument is wrong (XPTY0004).</exception>
    public static XPathEvaluationStatus PartialApply(ref XPathFunctionCall invocation)
    {
        var function = invocation.Arguments[0][0].TryGetFunction(out var candidate)
            ? candidate!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        var map = XdmMap.TryRead(invocation.Arguments[1], out var bound)
            ? bound!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        var fixedArguments = new XdmSequence[function.Arity];
        var isBound = new bool[function.Arity];
        var count = 0;
        foreach (var entry in map.Entries())
        {
            if (!entry.Key.TryGetInteger(out var key))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            if (key >= 1 && key <= function.Arity)
            {
                // The coercion rules apply to the bound value once, here, so a wrong value is an error of the application.
                fixedArguments[(int)key - 1] = FunctionConversion.Convert(
                    entry.Value,
                    function.Signature.Parameter((int)key - 1).Conversion,
                    invocation.Context.Annotations,
                    context: invocation.Context
                );
                isBound[(int)key - 1] = true;
                count++;
            }
        }

        if (count == 0)
        {
            invocation.Result = invocation.Arguments[0];
            return XPathEvaluationStatus.Ok;
        }

        var open = new List<int>();
        for (var i = 0; i < isBound.Length; i++)
        {
            if (!isBound[i])
            {
                open.Add(i);
            }
        }

        var partial = new PartialFunction(function.Signature.Keep(open), function, fixedArguments, open.ToArray());
        invocation.Result = XdmSequence.Create(XdmItem.FromFunction(partial));
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:op</c>: the function <c>fn($x, $y) { $x ⊙ $y }</c> of an operator.</summary>
    /// <exception cref="XPathException">The operator is not one of the supported operators (XPTY0004).</exception>
    public static XPathEvaluationStatus Op(ref XPathFunctionCall invocation)
    {
        var operatorName = invocation.Arguments[0][0].TryGetString(out var text)
            ? text!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        invocation.Result = OperatorFunctions.Get(
            operatorName,
            invocation.Context,
            invocation.Collations.DefaultCollation
        );
        return XPathEvaluationStatus.Ok;
    }

    /// <summary><c>fn:transitive-closure</c>: the nodes reachable from a node by applying a step one or more times, in document order without duplicates.</summary>
    /// <exception cref="XPathException">The step is no function item of arity one or lower, or it gives an item that is no node (XPTY0004), or the work budget is spent.</exception>
    public static XPathEvaluationStatus TransitiveClosure(ref XPathFunctionCall invocation)
    {
        var start = invocation.Arguments[0];
        var step = Callbacks.Require(invocation.Arguments[1], 1);
        if (start.IsEmpty)
        {
            invocation.Result = default;
            return XPathEvaluationStatus.Ok;
        }

        if (!start[0].IsGNode)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var found = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, NoLocation);
        try
        {
            var seen = new HashSet<XPathNode>();
            var seenJNodes = new HashSet<XPathJNode>();
            var hasJNode = false;
            var queue = new Queue<XdmItem>();
            var call = new XdmSequence[1];
            queue.Enqueue(start[0]);
            while (queue.Count > 0)
            {
                invocation.Context.Charge(1);
                call[0] = XdmSequence.Create(queue.Dequeue());
                var reached = Callbacks.Call(step, invocation.Context, call);
                for (var i = 0; i < reached.Count; i++)
                {
                    bool isNew;
                    if (reached[i].TryGetNode(out var node))
                    {
                        isNew = seen.Add(node);
                    }
                    else if (reached[i].TryGetJNode(out var jnode))
                    {
                        hasJNode = true;
                        isNew = seenJNodes.Add(jnode);
                    }
                    else
                    {
                        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                    }

                    if (isNew)
                    {
                        queue.Enqueue(reached[i]);
                        found.Add(reached[i]);
                    }
                }
            }

            invocation.Result = hasJNode ? OrderedGeneric(ref found) : Ordered(ref found);
        }
        finally
        {
            found.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    /// <summary>
    /// <c>fn:function-annotations</c>: the annotations of a function item (XQuery 4.0), one single-entry map per annotation in source order: the key is
    /// the name as an <c>xs:QName</c> and the value the sequence of the literals of the annotation, empty for an annotation without any. An argument that is no function item is XPTY0004.
    /// </summary>
    public static XPathEvaluationStatus FunctionAnnotations(ref XPathFunctionCall invocation)
    {
        // The parameter is fn(*): an item that is no function item is a type error.
        if (invocation.Arguments[0].Count != 1 || !invocation.Arguments[0][0].TryGetFunction(out var function))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (function!.Annotations.Count == 0)
        {
            invocation.Result = default;
            return XPathEvaluationStatus.Ok;
        }

        var annotations = function.Annotations;
        var maps = new XdmItem[annotations.Count];
        for (var i = 0; i < maps.Length; i++)
        {
            var name = annotations[i].Name;
            var key = XdmItem.FromQName(
                new XdmQName(
                    new XsdQName(name.NamespaceName.Length == 0 ? null : name.NamespaceName, name.LocalName),
                    null
                )
            );
            maps[i] = XdmItem.FromFunction(XdmMap.Empty.Put(key, XdmSequence.Create(annotations[i].Values)));
        }

        invocation.Result = XdmSequence.Create(maps);
        return XPathEvaluationStatus.Ok;
    }

    private static XPathEvaluationStatus Extremum(ref XPathFunctionCall invocation, int direction)
    {
        var arguments = invocation.Arguments;
        var input = arguments[0];
        var collation = invocation.Collations.Resolve(arguments, 1);
        var key = arguments.Length > 2 && !arguments[2].IsEmpty ? Callbacks.Require(arguments[2], 1) : null;
        var keys = KeysOf(input, key, invocation.Context, convertUntyped: true);
        var comparer = new ArrayBodies.KeyComparer(keys, invocation.Context, collation, exactNumbers: true);
        var best = 0;
        for (var i = 1; i < keys.Length; i++)
        {
            if (comparer.Compare(i, best) * direction > 0)
            {
                best = i;
            }
        }

        var result = new List<XdmItem>();
        for (var i = 0; i < keys.Length; i++)
        {
            if (comparer.Compare(i, best) == 0)
            {
                result.Add(input[i]);
            }
        }

        invocation.Result = XdmSequence.FromOwnedArray(result.ToArray());
        return XPathEvaluationStatus.Ok;
    }

    // The atomized key of each item; with convertUntyped, an xs:untypedAtomic key is cast to xs:double (FORG0001 when it is not a number).
    private static XdmSequence[] KeysOf(
        in XdmSequence input,
        XdmFunction? key,
        XPathEvaluationContext context,
        bool convertUntyped
    )
    {
        var call = new XdmSequence[1];
        var keys = new XdmSequence[input.Count];
        context.Charge(keys.Length);
        for (var i = 0; i < keys.Length; i++)
        {
            call[0] = XdmSequence.Create(input[i]);
            var atoms = XPathAtomization.Atomize(
                key is null ? call[0] : Callbacks.Call(key, context, call),
                context.Annotations
            );
            keys[i] = convertUntyped ? ToNumbers(atoms, context.Xsd11Floating) : atoms;
        }

        return keys;
    }

    private static XdmSequence ToNumbers(in XdmSequence atoms, bool xsd11Floating)
    {
        XdmItem[]? converted = null;
        for (var i = 0; i < atoms.Count; i++)
        {
            if (atoms[i].TryGetUntypedAtomic(out var lexical))
            {
                if (converted is null)
                {
                    converted = new XdmItem[atoms.Count];
                    for (var j = 0; j < converted.Length; j++)
                    {
                        converted[j] = atoms[j];
                    }
                }

                converted[i] = XdmItem.FromDouble(UntypedAtomicCast.ToDouble(lexical.AsSpan(), xsd11Floating));
            }
        }

        return converted is null ? atoms : XdmSequence.FromOwnedArray(converted);
    }

    private static XdmSequence Reordered(in XdmSequence input, int[] order)
    {
        var sorted = new XdmItem[order.Length];
        for (var i = 0; i < sorted.Length; i++)
        {
            sorted[i] = input[order[i]];
        }

        return XdmSequence.FromOwnedArray(sorted);
    }

    private static XdmFunction? OptionalPredicate(ReadOnlySpan<XdmSequence> arguments) =>
        arguments.Length > 1 && !arguments[1].IsEmpty ? Callbacks.Require(arguments[1], 2) : null;

    // The default predicate is fn:boolean#1, the effective boolean value of the item.
    private static bool Holds(
        XdmFunction? test,
        XPathEvaluationContext context,
        XdmSequence[] call,
        in XdmItem item,
        int index
    ) =>
        test is null
            ? XPathAtomization.EffectiveBooleanValue(XdmSequence.Create(item))
            : Test(test, context, call, item, index);

    private static bool Test(
        XdmFunction test,
        XPathEvaluationContext context,
        XdmSequence[] call,
        in XdmItem item,
        int index
    )
    {
        call[0] = XdmSequence.Create(item);
        call[1] = Position(index);
        return Callbacks.Truth(Callbacks.Call(test, context, call), context);
    }

    // The index of the first item for which the predicate of the call is not true, or the count when there is none.
    private static int FirstFailure(in XdmSequence input, in XdmSequence predicate, XPathEvaluationContext context)
    {
        var test = Callbacks.Require(predicate, 2);
        var call = new XdmSequence[2];
        var index = 0;
        while (index < input.Count && Test(test, context, call, input[index], index))
        {
            index++;
        }

        return index;
    }

    private static XdmSequence Range(in XdmSequence input, int start, int end)
    {
        var items = new XdmItem[end - start];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = input[start + i];
        }

        return XdmSequence.FromOwnedArray(items);
    }

    // The array whose members are the items of a range, one member per item.
    private static XdmItem Wrap(in XdmSequence input, int start, int end)
    {
        var members = new XdmSequence[end - start];
        for (var i = 0; i < members.Length; i++)
        {
            members[i] = XdmSequence.Create(input[start + i]);
        }

        return XdmArray.Create(members).ToItem();
    }

    // The 1-based position, as an xs:integer.
    private static XdmSequence Position(long zeroBased) => XdmSequence.Create(XdmItem.FromInteger(zeroBased + 1));

    // XNodes and JNodes in one result: every XNode before every JNode, each model in its own document order.
    private static XdmSequence OrderedGeneric(ref XdmItemList found)
    {
        var items = new XdmItem[found.Count];
        found.ToSequence().CopyTo(items);
        return XdmSequence.FromOwnedArray(GNodeOrder.SortDistinct(items).ToArray());
    }

    private static XdmSequence Ordered(ref XdmItemList found)
    {
        if (found.Count < 2)
        {
            return found.ToSequence();
        }

        var source = found.GetNodeSource();
        var ordered = XPathDocumentOrder.SortDistinct(ref source, null);
        try
        {
            found.Clear();
            foreach (var node in ordered.Nodes)
            {
                found.Add(XdmItem.FromNode(node));
            }
        }
        finally
        {
            ordered.Dispose();
        }

        return found.ToSequence();
    }
}
