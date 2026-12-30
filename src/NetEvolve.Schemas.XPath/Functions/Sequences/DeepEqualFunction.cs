namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:deep-equal</c> (Functions and Operators 1.0, 15.3.1) of XPath 2.0 to 3.1: whether two sequences have the same length and
/// equal items in turn. Atomic items are equal by <see cref="AtomicEquality"/> with NaN equal to NaN, nodes by
/// <see cref="NodeEquality"/>, and a node is never equal to an atomic value; the arguments are not atomized. Arrays are equal when
/// their members are deep-equal in turn, maps when they have the same keys and deep-equal values, and any other function item raises
/// FOTY0015 (F&amp;O 3.1, 14.3.1). XPath 4.0 has <see cref="Xpath4DeepEqualFunction"/>.
/// </summary>
internal sealed class DeepEqualFunction : SequenceFunction, ICollationAware
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    /// <summary>Initializes a new instance of the <see cref="DeepEqualFunction"/> class.</summary>
    public DeepEqualFunction()
        : base("deep-equal", 2, 3, [Items, Items, Collation]) { }

    /// <inheritdoc />
    /// <remarks>The masks must not overlap; XPath 4.0 sees the functions of XPath 3.1 as well, so the registry takes the first match and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions => XPathVersionMask.V20 | XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The collation is not registered (FOCH0002), a function item is neither a map nor an array (FOTY0015), or the nesting is too deep.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 2);

        var first = invocation.Arguments[0];
        var second = invocation.Arguments[1];
        invocation.Result = XdmSequence.Create(
            XdmItem.FromBoolean(SequencesEqual(in first, in second, invocation.Context, collation, 1))
        );
        return XPathEvaluationStatus.Ok;
    }

    private bool SequencesEqual(
        in XdmSequence first,
        in XdmSequence second,
        XPathEvaluationContext context,
        XPathCollation collation,
        int depth
    )
    {
        context.Limits.ThrowIfTooDeep(depth, NoLocation);
        var count = first.Count;
        if (count != second.Count)
        {
            return false;
        }

        for (var i = 0; i < count; i++)
        {
            if (!ItemsEqual(first[i], second[i], context, collation, depth))
            {
                return false;
            }
        }

        return true;
    }

    private bool ItemsEqual(
        in XdmItem first,
        in XdmItem second,
        XPathEvaluationContext context,
        XPathCollation collation,
        int depth
    )
    {
        if (first.TryGetNode(out var a))
        {
            return second.TryGetNode(out var b) && NodeEquality.DeepEqual(in a, in b, collation);
        }

        if (first.TryGetFunction(out var left))
        {
            return FunctionsEqual(left!, second, context, collation, depth);
        }

        if (second.TryGetFunction(out var other))
        {
            // The first item is atomic: a function item is a different kind of item, and one that is neither a map nor an array is an
            // error.
            return other is XdmArray or XdmMap ? false : throw XPathErrors.Exception(XPathErrorCodes.FOTY0015);
        }

        return !second.IsNode && AtomicEquality.AreEqual(in first, in second, nanEqual: true, context, collation);
    }

    private bool FunctionsEqual(
        XdmFunction left,
        in XdmItem second,
        XPathEvaluationContext context,
        XPathCollation collation,
        int depth
    )
    {
        if (left is not (XdmArray or XdmMap))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOTY0015);
        }

        if (!second.TryGetFunction(out var right))
        {
            return false;
        }

        if (right is not (XdmArray or XdmMap))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOTY0015);
        }

        return left switch
        {
            XdmArray leftArray => right is XdmArray rightArray
                && ArraysEqual(leftArray, rightArray, context, collation, depth),
            _ => right is XdmMap rightMap && MapsEqual((XdmMap)left, rightMap, context, collation, depth),
        };
    }

    private bool ArraysEqual(
        XdmArray first,
        XdmArray second,
        XPathEvaluationContext context,
        XPathCollation collation,
        int depth
    )
    {
        if (first.Size != second.Size)
        {
            return false;
        }

        for (var i = 0; i < first.Size; i++)
        {
            if (!SequencesEqual(first[i], second[i], context, collation, depth + 1))
            {
                return false;
            }
        }

        return true;
    }

    private bool MapsEqual(
        XdmMap first,
        XdmMap second,
        XPathEvaluationContext context,
        XPathCollation collation,
        int depth
    )
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        foreach (var entry in first.Entries())
        {
            if (
                !second.TryGet(entry.Key, out var other)
                || !SequencesEqual(entry.Value, other, context, collation, depth + 1)
            )
            {
                return false;
            }
        }

        return true;
    }
}
