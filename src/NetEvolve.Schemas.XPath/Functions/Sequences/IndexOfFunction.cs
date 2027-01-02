namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:index-of</c> (Functions and Operators 1.0, 15.1.3): the positions, counted from one, of the values of the first argument that
/// are equal to the second. Equality is <see cref="AtomicEquality"/> with NaN equal to nothing, so a search for NaN finds none, and
/// values that cannot be compared are skipped without an error. Under XPath 4.0 the values are contextually equal ones
/// (<see cref="Xpath4Comparison"/>: NaN equals NaN and numbers compare exactly), and the collation argument can be empty.
/// </summary>
internal sealed class IndexOfFunction : SequenceFunction, ICollationAware
{
    private readonly bool _xpath4;

    /// <summary>Initializes a new instance of the <see cref="IndexOfFunction"/> class, the function of XPath 2.0 to 3.1.</summary>
    public IndexOfFunction()
        : base("index-of", 2, 3, [Atomics, OneAtomic, Collation]) { }

    private IndexOfFunction(XPathParameterType collation)
        : base("index-of", 2, 3, [Atomics, OneAtomic, collation]) => _xpath4 = true;

    /// <summary>Creates the function of XPath 4.0.</summary>
    /// <returns>The function.</returns>
    public static IndexOfFunction CreateForXPath40() => new(new(XPathItemType.String, Occurrence.ZeroOrOne));

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">The collation is not registered (FOCH0002).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 2);

        var items = invocation.Arguments[0];
        var search = invocation.Arguments[1][0];
        if (items.IsUnreadLazy)
        {
            // The positions are found as the result is read, so a consumer that needs the first ones does not read the rest of an unbounded source (#3390).
            invocation.Result = CapturedSlots.Lazy(
                Positions(items, search, invocation.Context, collation),
                invocation.Context
            );
            return XPathEvaluationStatus.Ok;
        }

        var count = items.Count;
        var positions = default(XdmItemList);
        try
        {
            for (var i = 0; i < count; i++)
            {
                var equal = _xpath4
                    ? Xpath4Comparison.TryCompare(items[i], search, invocation.Context, collation, out var order)
                        && order == 0
                    : AtomicEquality.AreEqual(items[i], search, nanEqual: false, invocation.Context, collation);
                if (equal)
                {
                    positions.Add(XdmItem.FromInteger(i + 1L));
                }
            }

            invocation.Result = positions.ToSequence();
        }
        finally
        {
            positions.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    private IEnumerable<XdmItem> Positions(
        XdmSequence items,
        XdmItem search,
        XPathEvaluationContext context,
        XPathCollation collation
    )
    {
        long position = 0;
        using var cursor = items.Open();
        while (cursor.MoveNext())
        {
            position++;
            var item = cursor.Current;
            var equal = _xpath4
                ? Xpath4Comparison.TryCompare(item, search, context, collation, out var order) && order == 0
                : AtomicEquality.AreEqual(item, search, nanEqual: false, context, collation);
            if (equal)
            {
                yield return XdmItem.FromInteger(position);
            }
        }
    }
}
