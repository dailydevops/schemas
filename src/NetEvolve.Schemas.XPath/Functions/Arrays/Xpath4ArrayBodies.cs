namespace NetEvolve.Schemas.XPath.Functions.Arrays;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The bodies of the functions of the <c>array</c> namespace that Functions and Operators 4.0 adds (#50, #2775). A callback with fewer
/// parameters than the declared type is called with the leading arguments only (<see cref="Callbacks"/>).
/// </summary>
/// <remarks>
/// Limitations: <c>array:members</c> reads a JNode argument as the array that it wraps (the coercion rule of a JNode, slice 4 of #3011). <c>array:sort-by</c> reads a sort key definition as a map and ignores every entry other than <c>key</c>,
/// <c>collation</c>, and <c>order</c>; the collation applies to <c>xs:string</c> and <c>xs:untypedAtomic</c> keys, as in <c>array:sort</c>, so an <c>xs:anyURI</c> key
/// is ordered without it (the draft applies it to <c>xs:anyURI</c> too).
/// <c>array:index-of</c> compares as <c>fn:deep-equal</c> of XPath 4.0 does with its default options.
/// </remarks>
internal static class Xpath4ArrayBodies
{
    private static readonly SourceSpan NoLocation = new(-1, 0);
    private static readonly XdmItem KeyField = XdmItem.FromString("key");
    private static readonly XdmItem CollationField = XdmItem.FromString("collation");
    private static readonly XdmItem OrderField = XdmItem.FromString("order");

    // The changed signatures of the existing array functions: the callback may declare fewer parameters than the draft passes, and
    // array:for-each, array:filter, and array:for-each-pair pass the position as an extra argument. The XPath 3.1 bodies stay in ArrayBodies.

    /// <summary><c>array:get</c> with a default: the member at a position, or the default when the position is outside the array.</summary>
    public static XPathEvaluationStatus GetOrDefault(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var position = invocation.Arguments[1][0].GetSaturatedInteger();
        return Return(
            ref invocation,
            position >= 1 && position <= array.Size ? array[(int)position - 1] : invocation.Arguments[2]
        );
    }

    /// <summary><c>array:for-each</c>: the array of the results of <c>$action($member, $pos)</c>.</summary>
    /// <exception cref="XPathException">The action is no function item of arity two or lower (XPTY0004).</exception>
    public static XPathEvaluationStatus ForEach(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var action = Callbacks.Require(invocation.Arguments[1], 2);
        var call = new XdmSequence[2];
        var members = new XdmSequence[array.Size];
        for (var i = 0; i < members.Length; i++)
        {
            call[0] = array[i];
            call[1] = XdmSequence.Create(XdmItem.FromInteger(i + 1));
            members[i] = Callbacks.Call(action, invocation.Context, call).Materialize();
        }

        return ReturnArray(ref invocation, XdmArray.Create(members));
    }

    /// <summary><c>array:filter</c>: the members for which <c>$predicate($member, $pos)</c> is true; the empty sequence counts as false.</summary>
    /// <exception cref="XPathException">The predicate is no function item of arity two or lower, or it gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004).</exception>
    public static XPathEvaluationStatus Filter(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var test = Callbacks.Require(invocation.Arguments[1], 2);
        var call = new XdmSequence[2];
        var kept = new List<XdmSequence>();
        for (var i = 0; i < array.Size; i++)
        {
            call[0] = array[i];
            call[1] = XdmSequence.Create(XdmItem.FromInteger(i + 1));
            if (Callbacks.Truth(Callbacks.Call(test, invocation.Context, call), invocation.Context))
            {
                kept.Add(array[i]);
            }
        }

        return ReturnArray(ref invocation, XdmArray.Create(kept.ToArray()));
    }

    /// <summary><c>array:fold-left</c>: the members folded from the first to the last; the action may declare fewer than two parameters.</summary>
    public static XPathEvaluationStatus FoldLeft(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var accumulator = invocation.Arguments[1];
        var function = Callbacks.Require(invocation.Arguments[2], 2);
        var call = new XdmSequence[2];
        for (var i = 0; i < array.Size; i++)
        {
            call[0] = accumulator;
            call[1] = array[i];
            accumulator = Callbacks.Call(function, invocation.Context, call);
        }

        return Return(ref invocation, accumulator);
    }

    /// <summary><c>array:fold-right</c>: the members folded from the last to the first; the action may declare fewer than two parameters.</summary>
    public static XPathEvaluationStatus FoldRight(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var accumulator = invocation.Arguments[1];
        var function = Callbacks.Require(invocation.Arguments[2], 2);
        var call = new XdmSequence[2];
        for (var i = array.Size - 1; i >= 0; i--)
        {
            call[0] = array[i];
            call[1] = accumulator;
            accumulator = Callbacks.Call(function, invocation.Context, call);
        }

        return Return(ref invocation, accumulator);
    }

    /// <summary><c>array:for-each-pair</c>: the array of the results of <c>$action($member1, $member2, $pos)</c>, as far as the shorter array goes.</summary>
    public static XPathEvaluationStatus ForEachPair(ref XPathFunctionCall invocation)
    {
        var first = ArrayAt(invocation.Arguments, 0);
        var second = ArrayAt(invocation.Arguments, 1);
        var action = Callbacks.Require(invocation.Arguments[2], 3);
        var call = new XdmSequence[3];
        var members = new XdmSequence[Math.Min(first.Size, second.Size)];
        for (var i = 0; i < members.Length; i++)
        {
            call[0] = first[i];
            call[1] = second[i];
            call[2] = XdmSequence.Create(XdmItem.FromInteger(i + 1));
            members[i] = Callbacks.Call(action, invocation.Context, call).Materialize();
        }

        return ReturnArray(ref invocation, XdmArray.Create(members));
    }

    /// <summary><c>array:sort</c>: as in XPath 3.1, but the key function is optional (the empty sequence is <c>fn:data#1</c>) and may declare no parameter.</summary>
    /// <exception cref="XPathException">The collation is not registered (FOCH0002), the key is no function item of arity one or lower, or two keys cannot be compared (XPTY0004).</exception>
    public static XPathEvaluationStatus Sort(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var array = ArrayAt(arguments, 0);
        var collation = invocation.Collations.Resolve(arguments, 1);
        var key = arguments.Length > 2 && !arguments[2].IsEmpty ? Callbacks.Require(arguments[2], 1) : null;
        var call = new XdmSequence[1];
        var keys = new XdmSequence[array.Size];
        for (var i = 0; i < keys.Length; i++)
        {
            call[0] = array[i];
            keys[i] = XPathAtomization.Atomize(
                key is null ? array[i] : Callbacks.Call(key, invocation.Context, call),
                invocation.Context.Annotations
            );
        }

        return ReturnArray(
            ref invocation,
            Reordered(array, new ArrayBodies.KeyComparer(keys, invocation.Context, collation, exactNumbers: true))
        );
    }

    /// <summary><c>array:empty</c>: whether the array has no members.</summary>
    public static XPathEvaluationStatus Empty(ref XPathFunctionCall invocation) =>
        Return(ref invocation, XdmSequence.Create(XdmItem.FromBoolean(ArrayAt(invocation.Arguments, 0).Size == 0)));

    /// <summary><c>array:index-of</c>: the positions of the members that are deep-equal to the target.</summary>
    /// <exception cref="XPathException">The collation is not registered (FOCH0002), or a function item in a member is neither a map nor an array (FOTY0015).</exception>
    public static XPathEvaluationStatus IndexOf(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var target = invocation.Arguments[1];
        var collation = invocation.Collations.Resolve(invocation.Arguments, 2);
        var positions = new List<XdmItem>();
        for (var i = 0; i < array.Size; i++)
        {
            invocation.Context.Charge(1);
            if (SequencesEqual(array[i], target, invocation.Context, collation))
            {
                positions.Add(XdmItem.FromInteger(i + 1));
            }
        }

        return Return(ref invocation, XdmSequence.FromOwnedArray(positions.ToArray()));
    }

    /// <summary><c>array:index-where</c>: the positions of the members for which <c>$predicate($member, $pos)</c> is true.</summary>
    /// <exception cref="XPathException">The predicate is no function item of arity two or lower, or it gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004).</exception>
    public static XPathEvaluationStatus IndexWhere(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var predicate = Callbacks.Require(invocation.Arguments[1], 2);
        var call = new XdmSequence[2];
        var positions = new List<XdmItem>();
        for (var i = 0; i < array.Size; i++)
        {
            call[0] = array[i];
            call[1] = XdmSequence.Create(XdmItem.FromInteger(i + 1));
            if (Callbacks.Truth(Callbacks.Call(predicate, invocation.Context, call), invocation.Context))
            {
                positions.Add(XdmItem.FromInteger(i + 1));
            }
        }

        return Return(ref invocation, XdmSequence.FromOwnedArray(positions.ToArray()));
    }

    /// <summary><c>array:slice</c>: the members that <c>fn:slice</c> selects from the members, as an array; no position is an error.</summary>
    public static XPathEvaluationStatus Slice(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var members = new List<XdmSequence>();
        foreach (
            var position in SliceFunction.Positions(
                array.Size,
                SliceFunction.IntegerAt(invocation.Arguments, 1),
                SliceFunction.IntegerAt(invocation.Arguments, 2),
                SliceFunction.IntegerAt(invocation.Arguments, 3),
                invocation.Context
            )
        )
        {
            members.Add(array[position]);
        }

        return ReturnArray(ref invocation, XdmArray.Create(members.ToArray()));
    }

    /// <summary><c>array:foot</c>: the last member.</summary>
    /// <exception cref="XPathException">The array is empty (FOAY0001).</exception>
    public static XPathEvaluationStatus Foot(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        return Return(
            ref invocation,
            array.Size > 0 ? array[array.Size - 1] : throw XPathErrors.Exception(XPathErrorCodes.FOAY0001)
        );
    }

    /// <summary><c>array:trunk</c>: the array without its last member; it shares the storage of the source.</summary>
    /// <exception cref="XPathException">The array is empty (FOAY0001).</exception>
    public static XPathEvaluationStatus Trunk(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        return ReturnArray(
            ref invocation,
            array.Size > 0 ? array.Slice(0, array.Size - 1) : throw XPathErrors.Exception(XPathErrorCodes.FOAY0001)
        );
    }

    /// <summary><c>array:build</c>: an array with one member for each item of the input, the result of <c>$action($item, $pos)</c> or the item itself.</summary>
    /// <exception cref="XPathException">The action is no function item of arity two or lower (XPTY0004).</exception>
    public static XPathEvaluationStatus Build(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var hasAction = invocation.Arguments.Length > 1 && !invocation.Arguments[1].IsEmpty;
        var action = hasAction ? Callbacks.Require(invocation.Arguments[1], 2) : null;
        invocation.Context.Limits.ThrowIfSequenceTooLarge(input.Count, NoLocation);

        var call = new XdmSequence[2];
        var members = new XdmSequence[input.Count];
        for (var i = 0; i < members.Length; i++)
        {
            call[0] = XdmSequence.Create(input[i]);
            call[1] = XdmSequence.Create(XdmItem.FromInteger(i + 1));
            members[i] = action is null ? call[0] : Callbacks.Call(action, invocation.Context, call).Materialize();
        }

        return ReturnArray(ref invocation, XdmArray.Create(members));
    }

    /// <summary><c>array:split</c>: the members as a sequence of arrays of one member.</summary>
    public static XPathEvaluationStatus Split(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var items = new XdmItem[array.Size];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = XdmArray.Create([array[i]]).ToItem();
        }

        return Return(ref invocation, XdmSequence.FromOwnedArray(items));
    }

    /// <summary><c>array:items</c>: the members, concatenated in order; an array in a member stays an item.</summary>
    public static XPathEvaluationStatus Items(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var items = new List<XdmItem>();
        for (var i = 0; i < array.Size; i++)
        {
            var member = array[i];
            for (var j = 0; j < member.Count; j++)
            {
                items.Add(member[j]);
            }

            invocation.Context.Limits.ThrowIfSequenceTooLarge(items.Count, NoLocation);
        }

        return Return(ref invocation, XdmSequence.FromOwnedArray(items.ToArray()));
    }

    /// <summary><c>array:members</c>: one JNode for each member of an array, as <c>jtree($array)/child::*</c>: the key is the position, the value is the member, and all share one new root.</summary>
    /// <exception cref="XPathException">The argument is no array (XPTY0004).</exception>
    public static XPathEvaluationStatus Members(ref XPathFunctionCall invocation)
    {
        var item = invocation.Arguments[0][0];
        var array =
            item.TryGetJNode(out var wrapper) && wrapper.Value.Count == 1 ? ArrayOf(wrapper.Value[0]) : ArrayOf(item);
        var root = XPathJNode.Create(XdmSequence.Create(array.ToItem()));
        var items = new List<XdmItem>(array.Size);
        foreach (var child in root.Children())
        {
            items.Add(XdmItem.FromJNode(in child));
            invocation.Context.Limits.ThrowIfSequenceTooLarge(items.Count, NoLocation);
        }

        return Return(ref invocation, XdmSequence.FromOwnedArray(items.ToArray()));
    }

    /// <summary><c>array:of-members</c>: the array with one member for each JNode of the input, which is the value of the JNode.</summary>
    /// <exception cref="XPathException">An item of the input is no JNode (XPTY0004).</exception>
    public static XPathEvaluationStatus OfMembers(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var members = new XdmSequence[input.Count];
        for (var i = 0; i < members.Length; i++)
        {
            members[i] = input[i].TryGetJNode(out var jnode)
                ? jnode.Value
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return ReturnArray(ref invocation, XdmArray.Create(members));
    }

    /// <summary>
    /// <c>array:sort-by</c>: the members ordered by the sort key definitions in major-to-minor order; a definition is a map with the
    /// optional entries <c>key</c> (default <c>fn:data#1</c>), <c>collation</c>, and <c>order</c> (<see langword="ascending"/> or <see langword="descending"/>).
    /// No definition is one definition with the defaults. The sort is stable, so a descending order reverses the comparison and not the
    /// equal members.
    /// </summary>
    /// <exception cref="XPathException">A definition is no map or has a field of the wrong type or value (XPTY0004), the collation is not registered (FOCH0002), a key function item has no typed value (FOTY0013), or two keys cannot be compared (XPTY0004).</exception>
    public static XPathEvaluationStatus SortBy(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var comparer = SortByComparer(
            invocation.Arguments[1],
            array.Size,
            i => array[i],
            invocation.Context,
            invocation.Collations
        );
        return ReturnArray(ref invocation, Reordered(array, comparer));
    }

    /// <summary>
    /// <c>array:sort-with</c>: the members ordered by the comparators in major-to-minor order. A comparator gets two members and gives an
    /// <c>xs:integer</c> in the way of <c>fn:compare</c>; a later comparator is called only for members that the earlier ones find equal. The sort is stable.
    /// </summary>
    /// <exception cref="XPathException">There is no comparator, a comparator is no function item of arity two or lower, or it gives a value that is not one <c>xs:integer</c> (XPTY0004), or a comparator raises an error.</exception>
    public static XPathEvaluationStatus SortWith(ref XPathFunctionCall invocation)
    {
        var array = ArrayAt(invocation.Arguments, 0);
        var comparer = SortWithComparer(invocation.Arguments[1], array.Size, i => array[i], invocation.Context);
        return ReturnArray(ref invocation, Reordered(array, comparer));
    }

    /// <summary>
    /// Builds the comparer of <c>array:sort-by</c> and <c>fn:sort-by</c> over the elements <c>0</c> to <c>size - 1</c>: one key per element and
    /// definition, computed once. No definition is one definition with the defaults.
    /// </summary>
    /// <param name="definitions">The sort key definitions: maps with the optional entries <c>key</c>, <c>collation</c>, and <c>order</c>.</param>
    /// <param name="size">The number of elements.</param>
    /// <param name="element">The element at an index, the argument of the key function.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="collations">The collations of the call.</param>
    /// <returns>The comparer of element indexes.</returns>
    /// <exception cref="XPathException">A definition is no map or has a field of the wrong type or value (XPTY0004), the collation is not registered (FOCH0002), a key function item has no typed value (FOTY0013), or two keys cannot be compared (XPTY0004).</exception>
    internal static IComparer<int> SortByComparer(
        in XdmSequence definitions,
        int size,
        Func<int, XdmSequence> element,
        XPathEvaluationContext context,
        CollationScope collations
    )
    {
        var count = Math.Max(definitions.Count, 1);
        var comparers = new IComparer<int>[count];
        var call = new XdmSequence[1];
        context.Charge(size);
        for (var d = 0; d < count; d++)
        {
            var definition = definitions.IsEmpty ? XdmMap.Empty : MapOf(definitions[d]);
            var key = FieldFunction(definition);
            var collation = collations.Resolve([CollationOf(definition)], 0);
            var descending = IsDescending(definition);

            var keys = new XdmSequence[size];
            for (var i = 0; i < keys.Length; i++)
            {
                call[0] = element(i);
                keys[i] = XPathAtomization.Atomize(
                    key is null ? call[0] : Callbacks.Call(key, context, call),
                    context.Annotations
                );
            }

            var comparer = new ArrayBodies.KeyComparer(keys, context, collation, exactNumbers: true);
            comparers[d] = descending ? new ReversedComparer(comparer) : comparer;
        }

        return new ChainedComparer(comparers);
    }

    /// <summary>Builds the comparer of <c>array:sort-with</c> and <c>fn:sort-with</c> over the elements <c>0</c> to <c>size - 1</c>.</summary>
    /// <param name="supplied">The comparators; at least one.</param>
    /// <param name="size">The number of elements.</param>
    /// <param name="element">The element at an index, the argument of a comparator.</param>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The comparer of element indexes.</returns>
    /// <exception cref="XPathException">There is no comparator, or a comparator is no function item of arity two or lower (XPTY0004).</exception>
    internal static IComparer<int> SortWithComparer(
        in XdmSequence supplied,
        int size,
        Func<int, XdmSequence> element,
        XPathEvaluationContext context
    )
    {
        if (supplied.IsEmpty)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var comparators = new XdmFunction[supplied.Count];
        for (var i = 0; i < comparators.Length; i++)
        {
            comparators[i] = Callbacks.Require(XdmSequence.Create(supplied[i]), 2);
        }

        context.Charge(size);
        return new CallbackComparer(element, comparators, context);
    }

    /// <summary>Sorts the indexes <c>0</c> to <c>count - 1</c> with a stable merge sort.</summary>
    /// <param name="count">The number of elements.</param>
    /// <param name="comparer">The comparer.</param>
    /// <returns>The indexes in sorted order.</returns>
    internal static int[] SortedOrder(int count, IComparer<int> comparer)
    {
        var order = new int[count];
        for (var i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        ArrayBodies.MergeSort(order, new int[order.Length], 0, order.Length, comparer);
        return order;
    }

    private static XdmArray Reordered(XdmArray array, IComparer<int> comparer)
    {
        var order = SortedOrder(array.Size, comparer);
        var members = new XdmSequence[order.Length];
        for (var i = 0; i < members.Length; i++)
        {
            members[i] = array[order[i]];
        }

        return XdmArray.Create(members);
    }

    private static bool SequencesEqual(
        in XdmSequence first,
        in XdmSequence second,
        XPathEvaluationContext context,
        XPathCollation collation
    )
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        for (var i = 0; i < first.Count; i++)
        {
            if (!Xpath4DeepEquality.ItemsEqual(first[i], second[i], context, collation))
            {
                return false;
            }
        }

        return true;
    }

    private static XdmMap MapOf(in XdmItem item) =>
        item.TryGetFunction(out var function) && function is XdmMap map
            ? map
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    // The value of a field of a sort key definition: empty when the field is absent; with single, at most one item.
    private static XdmSequence FieldOf(XdmMap definition, in XdmItem field, bool single)
    {
        if (!definition.TryGet(field, out var value))
        {
            return default;
        }

        return !single || value.Count <= 1 ? value : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // The collation URI of a definition, which must be one xs:string when it is present.
    private static XdmSequence CollationOf(XdmMap definition)
    {
        var value = FieldOf(definition, CollationField, single: true);
        return value.IsEmpty || value[0].TryGetString(out _)
            ? value
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static XdmFunction? FieldFunction(XdmMap definition)
    {
        var value = FieldOf(definition, KeyField, single: false);
        return value.IsEmpty ? null : Callbacks.Require(value, 1);
    }

    private static bool IsDescending(XdmMap definition)
    {
        var value = FieldOf(definition, OrderField, single: true);
        if (value.IsEmpty)
        {
            return false;
        }

        return value[0].TryGetString(out var text) && text is "ascending" or "descending"
            ? text == "descending"
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static XPathEvaluationStatus Return(ref XPathFunctionCall invocation, XdmSequence result)
    {
        invocation.Result = result;
        return XPathEvaluationStatus.Ok;
    }

    private static XPathEvaluationStatus ReturnArray(ref XPathFunctionCall invocation, XdmArray result) =>
        Return(ref invocation, XdmSequence.Create(result.ToItem()));

    // A JNode is replaced by its value before the type check (XPath 4.0, Coercion Rules).
    private static XdmArray ArrayOf(in XdmItem item) =>
        item.TryGetJNode(out var jnode) && jnode.Value.Count == 1 ? ArrayOf(jnode.Value[0])
        : XdmArray.TryGet(item, out var array) ? array!
        : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    private static XdmArray ArrayAt(ReadOnlySpan<XdmSequence> arguments, int index) => ArrayOf(arguments[index][0]);

    // Compares in the reverse direction, so a descending order keeps equal members in their input order under a stable sort.
    private sealed class ReversedComparer(IComparer<int> inner) : IComparer<int>
    {
        public int Compare(int x, int y) => inner.Compare(y, x);
    }

    // The first comparer that finds the members unequal decides.
    private sealed class ChainedComparer(IComparer<int>[] comparers) : IComparer<int>
    {
        public int Compare(int x, int y)
        {
            foreach (var comparer in comparers)
            {
                var order = comparer.Compare(x, y);
                if (order != 0)
                {
                    return order;
                }
            }

            return 0;
        }
    }

    private sealed class CallbackComparer(
        Func<int, XdmSequence> element,
        XdmFunction[] comparators,
        XPathEvaluationContext context
    ) : IComparer<int>
    {
        private readonly XdmSequence[] _call = new XdmSequence[2];

        public int Compare(int x, int y)
        {
            foreach (var comparator in comparators)
            {
                _call[0] = element(x);
                _call[1] = element(y);
                var result = Callbacks.Call(comparator, context, _call);
                if (result.Count != 1 || !result[0].TryGetBigInteger(out var order))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                if (!order.IsZero)
                {
                    return order.Sign;
                }
            }

            return 0;
        }
    }
}
