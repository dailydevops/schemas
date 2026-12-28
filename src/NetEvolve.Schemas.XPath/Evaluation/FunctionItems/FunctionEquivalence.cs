namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The relations that decide whether two function items are equivalent (Data Model 4.0, function equivalence): values are
/// <em>identical</em> when they have the same items in turn, and function items are recognizably equivalent when they have the same
/// originating form and the same captured context.
/// </summary>
internal static class FunctionEquivalence
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    /// <summary>Determines whether two values are identical: pairwise the same atomic type and an equal value (by <c>eq</c>, with the codepoint collation), the same node, identical members and entries, or equivalent function items.</summary>
    /// <param name="first">The first value.</param>
    /// <param name="second">The second value.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="depth">The nesting depth, which the depth limit bounds.</param>
    /// <returns><see langword="true"/> when the values are identical.</returns>
    internal static bool Identical(
        in XdmSequence first,
        in XdmSequence second,
        XPathEvaluationContext context,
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
            if (!Identical(first[i], second[i], context, depth))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Determines whether two function items that are neither maps nor arrays are recognizably equivalent.</summary>
    /// <param name="first">The first function item.</param>
    /// <param name="second">The second function item.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="depth">The nesting depth, which the depth limit bounds.</param>
    /// <returns><see langword="true"/> for the same function item or two that the processor recognizes as equivalent.</returns>
    internal static bool Equivalent(XdmFunction first, XdmFunction second, XPathEvaluationContext context, int depth) =>
        ReferenceEquals(first, second) || first.IsRecognizablyEquivalent(second, context, depth);

    private static bool Identical(in XdmItem first, in XdmItem second, XPathEvaluationContext context, int depth)
    {
        if (first.TryGetJNode(out var leftJNode))
        {
            return second.TryGetJNode(out var rightJNode) && leftJNode.Equals(rightJNode);
        }

        if (first.TryGetNode(out var leftNode))
        {
            return second.TryGetNode(out var rightNode) && leftNode.Equals(rightNode);
        }

        if (first.TryGetFunction(out var left))
        {
            return second.TryGetFunction(out var right) && FunctionsIdentical(left!, right!, context, depth);
        }

        return !second.IsGNode
            && !second.TryGetFunction(out _)
            && first.TypeId == second.TypeId
            && AtomicEquality.AreEqual(in first, in second, nanEqual: false, context, CodepointCollation.Instance);
    }

    private static bool FunctionsIdentical(
        XdmFunction left,
        XdmFunction right,
        XPathEvaluationContext context,
        int depth
    )
    {
        if (left is XdmArray leftArray)
        {
            if (right is not XdmArray rightArray || leftArray.Size != rightArray.Size)
            {
                return false;
            }

            for (var i = 0; i < leftArray.Size; i++)
            {
                if (!Identical(leftArray[i], rightArray[i], context, depth + 1))
                {
                    return false;
                }
            }

            return true;
        }

        if (left is XdmMap leftMap)
        {
            if (right is not XdmMap rightMap || leftMap.Count != rightMap.Count)
            {
                return false;
            }

            foreach (var entry in leftMap.Entries())
            {
                if (!rightMap.TryGet(entry.Key, out var other) || !Identical(entry.Value, other, context, depth + 1))
                {
                    return false;
                }
            }

            return true;
        }

        return right is not (XdmArray or XdmMap) && Equivalent(left, right, context, depth);
    }
}
