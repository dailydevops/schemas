namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:distinct-values</c> (Functions and Operators 1.0, 15.1.6): the values of the argument without the repeats, in the order
/// of their first occurrence, which keeps the value and the type of the first of a group of equal values. Equality is
/// <see cref="AtomicEquality"/> with NaN equal to NaN, and strings compare in the collation.
/// </summary>
/// <remarks>The values go through a hash set, so the cost is linear in the number of values; the set is the one allocation of a call that has two or more values. A host collation hashes through <see cref="XPathCollation.GetHashCode(string)"/>: its default is a constant, so strings under such a collation cost quadratic time until the host overrides it.</remarks>
internal sealed class DistinctValuesFunction : SequenceFunction, ICollationAware
{
    private readonly bool _xpath4;

    /// <summary>Initializes a new instance of the <see cref="DistinctValuesFunction"/> class.</summary>
    public DistinctValuesFunction()
        : this(xpath4: false) { }

    // The collation of the XPath 4.0 function may be the empty sequence, which selects the default collation.
    private DistinctValuesFunction(bool xpath4)
        : base("distinct-values", 1, 2, [Atomics, xpath4 ? OptionalString : Collation]) => _xpath4 = xpath4;

    /// <summary>Creates the function of XPath 4.0, which tells numbers of different types apart by their exact values.</summary>
    /// <returns>The function.</returns>
    public static DistinctValuesFunction CreateForXPath40() => new(xpath4: true);

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">The collation is not registered (FOCH0002).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 1);

        var items = invocation.Arguments[0];
        var count = items.Count;
        if (count <= 1)
        {
            invocation.Result = items;
            return XPathEvaluationStatus.Ok;
        }

        // Without a float or a double, equal numbers are equal exactly, so the hash can tell integers and decimals apart.
        var exact = true;
        for (var i = 0; i < count && exact; i++)
        {
            exact = items[i].Kind is not (XdmItemKind.XsFloat or XdmItemKind.XsDouble);
        }

        var seen = new HashSet<XdmItem>(
            AtomicEquality.CreateDistinctComparer(invocation.Context, collation, exact, _xpath4)
        );
        var kept = default(XdmItemList);
        try
        {
            for (var i = 0; i < count; i++)
            {
                invocation.Context.Charge(1);
                var item = items[i];
                if (seen.Add(item))
                {
                    kept.Add(item);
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
}
