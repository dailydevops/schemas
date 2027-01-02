namespace NetEvolve.Schemas.XPath.Evaluation.Lookup;

using System.Collections.Generic;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of the lookup operators (XPath 3.1, 3.11.3): the postfix <c>E?key</c> reads every item of <c>E</c>, the unary
/// <c>?key</c> reads the context item (under XPath 4.0 the context value, which may be a sequence). A map gives the value of each key (every value for the wildcard) and an array the member at each
/// position (every member for the wildcard); the results are concatenated in order, without intermediate arrays. A JNode is looked up
/// through its <c>jvalue</c> (XPath 4.0).
/// </summary>
/// <remarks>
/// The key expression of a parenthesized key is evaluated once and atomized; a key that is missing in a map gives nothing, but a key that no field of a labeled record declares is XPTY0004. An array
/// reads its member through its function item, so a key that is no <c>xs:integer</c> is XPTY0004 and a position outside the array is
/// FOAY0001, exactly as for the call <c>$array($key)</c>.
/// </remarks>
internal sealed class LookupNode : ExecutableNode
{
    private readonly ExecutableNode? _operand;
    private readonly LookupKeyKind _kind;
    private readonly XdmItem _name;
    private readonly ExecutableNode? _key;
    private readonly SourceSpan _location;
    private readonly bool _guardsKey;
    private readonly bool _acceptsIntegralDecimal;
    private readonly bool _readsContextValue;

    /// <summary>Initializes a new instance of the <see cref="LookupNode"/> class.</summary>
    /// <param name="operand">The operand; <see langword="null"/> for the unary lookup.</param>
    /// <param name="kind">The kind of the key specifier.</param>
    /// <param name="keyName">The name of a name key.</param>
    /// <param name="key">The integer literal or parenthesized expression of the key.</param>
    /// <param name="location">The location of the lookup.</param>
    /// <param name="guardsKey">Whether the key expression is left unevaluated when the operand is the empty sequence (XPath 4.0).</param>
    /// <param name="acceptsIntegralDecimal">Whether a decimal key with an integer value selects the member of an array at that position (XPath 4.0).</param>
    /// <param name="readsContextValue">Whether the unary lookup reads the whole context value, which may be a sequence, instead of the context item (XPath 4.0).</param>
    public LookupNode(
        ExecutableNode? operand,
        LookupKeyKind kind,
        string? keyName,
        ExecutableNode? key,
        SourceSpan location,
        bool guardsKey = false,
        bool acceptsIntegralDecimal = false,
        bool readsContextValue = false
    )
    {
        _readsContextValue = readsContextValue;
        _guardsKey = guardsKey;
        _acceptsIntegralDecimal = acceptsIntegralDecimal;
        _operand = operand;
        _kind = kind;
        _name = keyName is null ? default : XdmItem.FromString(keyName);
        _key = key;
        _location = location;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">The context item is absent for the unary lookup (XPDY0002), an item is neither a map nor an array the key of an array is no integer or a record has no field of the key (XPTY0004), or a position is outside the array (FOAY0001).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        XdmSequence operand;
        if (_operand is null)
        {
            // XPath 4.0: the unary lookup is the postfix lookup on the context value, which may be any sequence.
            operand =
                _readsContextValue
                    ? context.ContextValue
                        ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002, _location.Offset, _location.Length)
                : context.ContextItem is { } item ? XdmSequence.Create(item)
                : throw XPathErrors.Exception(XPathErrorCodes.XPDY0002, _location.Offset, _location.Length);
        }
        else
        {
            operand = _operand.Evaluate(context);
        }

        // XPath 4.0: the key is not needed when there is nothing to look it up in, so an error in it is not raised.
        if (_guardsKey && _operand is not null && !operand.IsUnreadLazy && operand.IsEmpty)
        {
            return operand;
        }

        var keys = _kind switch
        {
            LookupKeyKind.Name => XdmSequence.Create(_name),
            LookupKeyKind.Wildcard => default,
            _ => XPathAtomization.Atomize(_key!.Evaluate(context), context.Annotations, context.Limits),
        };

        // An operand that nobody has read (fn:generate, a range) is looked up item by item as the result is read, so a consumer that needs
        // the first items of an unbounded source gets them (#3390). The keys were evaluated above, once; only the operand is deferred.
        if (_operand is not null && operand.IsUnreadLazy && !IsRange(_operand))
        {
            return CapturedSlots.Lazy(Stream(operand, keys, context), context);
        }

        var results = new XdmItemList(context.Limits.MaxSequenceSize, _location);
        try
        {
            LookupItems(in operand, in keys, context, ref results, depth: 0);

            return results.ToSequence();
        }
        finally
        {
            results.Dispose();
        }
    }

    // A range is a lazy sequence too, but a bounded one that is cheap to read at once: it keeps the eager result and its errors where they were.
    private static bool IsRange(ExecutableNode operand) => operand is RangeNode;

    private IEnumerable<XdmItem> Stream(XdmSequence operand, XdmSequence keys, XPathEvaluationContext context)
    {
        var limit = context.Limits.MaxSequenceSize;
        long produced = 0;
        using var cursor = operand.Open();
        while (cursor.MoveNext())
        {
            var found = LookupOne(cursor.Current, keys, context);
            for (var i = 0; i < found.Count; i++)
            {
                if (++produced > limit)
                {
                    throw XPathLimitErrors.SequenceSize(limit, _location);
                }

                yield return found[i];
            }
        }
    }

    private XdmSequence LookupOne(XdmItem item, XdmSequence keys, XPathEvaluationContext context)
    {
        var results = new XdmItemList(context.Limits.MaxSequenceSize, _location);
        try
        {
            var single = XdmSequence.Create(item);
            LookupItems(in single, in keys, context, ref results, depth: 0);

            return results.ToSequence();
        }
        finally
        {
            results.Dispose();
        }
    }

    // XPath 4.0, "Postfix Lookup Expressions": a JNode is replaced by the items of its jvalue, which may be JNodes again.
    private void LookupItems(
        in XdmSequence operand,
        in XdmSequence keys,
        XPathEvaluationContext context,
        ref XdmItemList results,
        int depth
    )
    {
        for (var i = 0; i < operand.Count; i++)
        {
            var item = operand[i];
            if (item.TryGetJNode(out var jnode))
            {
                context.Limits.ThrowIfTooDeep(depth, _location);
                LookupItems(jnode.Value, in keys, context, ref results, depth + 1);
                continue;
            }

            if (!item.TryGetFunction(out var function))
            {
                throw NotLookupable();
            }

            switch (function)
            {
                case XdmMap map:
                    LookupMap(map, in keys, ref results);
                    break;
                case XdmArray array:
                    LookupArray(array, in keys, context, ref results);
                    break;
                default:
                    throw NotLookupable();
            }
        }
    }

    private void LookupMap(XdmMap map, in XdmSequence keys, ref XdmItemList results)
    {
        if (_kind == LookupKeyKind.Wildcard)
        {
            foreach (var entry in map.Entries())
            {
                results.AddRange(entry.Value);
            }

            return;
        }

        for (var i = 0; i < keys.Count; i++)
        {
            if (map.TryGet(keys[i], out var value))
            {
                results.AddRange(in value);
            }
            else if (map.Label is { } label && !label.HasField(keys[i]))
            {
                // XPath 4.0, Lookup Expressions: a key that no field of the labeled record type declares is a type error.
                throw NotLookupable();
            }
        }
    }

    private void LookupArray(
        XdmArray array,
        in XdmSequence keys,
        XPathEvaluationContext context,
        ref XdmItemList results
    )
    {
        if (_kind == LookupKeyKind.Wildcard)
        {
            for (var member = 0; member < array.Size; member++)
            {
                results.AddRange(array[member]);
            }

            return;
        }

        for (var i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            if (key.TryGetInteger(out var position))
            {
                if (position < 1 || position > array.Size)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FOAY0001, _location.Offset, _location.Length);
                }

                results.AddRange(array[(int)position - 1]);
            }
            else if (
                _acceptsIntegralDecimal
                && key.TryGetDecimal(out var number)
                && TryGetIntegralValue(number, out var wide)
            )
            {
                // XPath 4.0: a decimal with an integer value is converted to the member position, as the coercion rules do.
                if (wide < 1 || wide > array.Size)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FOAY0001, _location.Offset, _location.Length);
                }

                results.AddRange(array[(int)wide - 1]);
            }
            else
            {
                // Not an inline integer: the function conversion of the array call decides between a cast, XPTY0004, and a position.
                results.AddRange(array.Invoke(context, [XdmSequence.Create(key)]));
            }
        }
    }

    private static bool TryGetIntegralValue(XsdDecimal number, out BigInteger value)
    {
        if (number.Sign == 0)
        {
            value = BigInteger.Zero;
            return true;
        }

        if (number.Scale <= 0)
        {
            value = number.Mantissa * BigInteger.Pow(10, -number.Scale);
            return true;
        }

        value = BigInteger.DivRem(number.Mantissa, BigInteger.Pow(10, number.Scale), out var remainder);
        return remainder.IsZero;
    }

    private XPathException NotLookupable() =>
        XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
}
