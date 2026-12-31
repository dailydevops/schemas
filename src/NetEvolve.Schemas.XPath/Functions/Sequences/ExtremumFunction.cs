namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The base of <c>fn:min</c> and <c>fn:max</c> (Functions and Operators 1.0, 15.4.3 and 15.4.4): the least or the greatest value of the
/// argument. <c>xs:untypedAtomic</c> values are cast to <c>xs:double</c>; numbers are promoted to the type of the widest number in the
/// sequence and so is the result; a NaN makes the result NaN; strings and URIs compare in the collation (by codepoint without one) and the result is the selected
/// string with its own type (a derived string type survives), or an <c>xs:string</c> for a URI; booleans compare as booleans; dates,
/// times, dateTimes, and the two duration subtypes compare through the entries of the comparison operator table (<see cref="TemporalAggregation"/>), with the implicit timezone of the dynamic context for a value
/// without a timezone; binary values (XPath 3.1 only) compare as octet sequences, and values that cannot be ordered together are FORG0006.
/// Under XPath 4.0 the order is the one of <c>fn:compare</c> (<see cref="Xpath4Comparison"/>): the result is a value of the input, without
/// promotion, the first NaN is the result, and the collation argument can be empty.
/// </summary>
/// <remarks>
/// Limitations of XPath 2.0 to 3.1: <c>xs:duration</c> and the Gregorian types have no order and are FORG0006, as are values of two types of the temporal
/// family; strings compare in the collation of the call, the codepoint collation without one. Equal values: the first of them is the result.
/// </remarks>
internal abstract class ExtremumFunction : SequenceFunction, IItemSpanFunction, ICollationAware
{
    private readonly ComparisonRelation _better;
    private readonly bool _binaryOrdering;
    private readonly bool _xpath4;

    /// <summary>Initializes a new instance of the <see cref="ExtremumFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="better">The relation that a value has to a result that it replaces: less than for the least, greater than for the greatest.</param>
    /// <param name="binaryOrdering">Whether the binary types are ordered, which is the XPath 3.1 variant.</param>
    /// <exception cref="System.ArgumentException"><paramref name="localName"/> is empty.</exception>
    protected ExtremumFunction(string localName, ComparisonRelation better, bool binaryOrdering)
        : base(localName, 1, 2, [Atomics, Collation])
    {
        _better = better;
        _binaryOrdering = binaryOrdering;
    }

    /// <summary>Initializes a new instance of the <see cref="ExtremumFunction"/> class, the function of XPath 4.0.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="better">The relation that a value has to a result that it replaces.</param>
    /// <param name="collation">The type of the collation parameter.</param>
    protected ExtremumFunction(string localName, ComparisonRelation better, XPathParameterType collation)
        : base(localName, 1, 2, [Atomics, collation])
    {
        _better = better;
        _xpath4 = true;
    }

    /// <summary>Gets <c>xs:string?</c>: the collation parameter of XPath 4.0.</summary>
    protected static XPathParameterType OptionalCollation => new(XPathItemType.String, Occurrence.ZeroOrOne);

    /// <inheritdoc />
    /// <remarks>The binary types are ordered as octet sequences from XPath 3.1 only (F&amp;O 3.1, 14.4); XPath 2.0 and 3.0 raise FORG0006 for them.</remarks>
    public sealed override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40
        : _binaryOrdering ? XPathVersionMask.V31
        : XPathVersionMask.V20 | XPathVersionMask.V30;

    /// <inheritdoc />
    /// <exception cref="XPathException">The values cannot be ordered together (FORG0006), an <c>xs:untypedAtomic</c> value is not an <c>xs:double</c> (FORG0001), or the collation is not registered (FOCH0002).</exception>
    public sealed override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 1);
        invocation.Result = InvokeOver(
            ReferenceEquals(collation, CodepointCollation.Instance) ? this : new Collated(this, collation),
            in invocation.Arguments[0],
            invocation.Context
        );
        return XPathEvaluationStatus.Ok;
    }

    /// <inheritdoc />
    public XdmSequence InvokeOver(XPathEvaluationContext context, ReadOnlySpan<XdmItem> items) =>
        Pick(items, context, CodepointCollation.Instance);

    private XdmSequence Pick(ReadOnlySpan<XdmItem> items, XPathEvaluationContext context, XPathCollation collation)
    {
        if (items.IsEmpty)
        {
            return default;
        }

        if (_xpath4)
        {
            return XdmSequence.Create(PickXpath4(items, context, collation));
        }

        var family = Classify(items, out var rank);
        return XdmSequence.Create(
            family switch
            {
                Family.Numeric => PickNumber(items, rank, context.Xsd11Floating),
                Family.Text => PickText(items, collation),
                Family.Temporal => PickTemporal(items, context),
                Family.Binary => PickBinary(items),
                _ => PickBoolean(items),
            }
        );
    }

    // Every value is compared with the best one so far: what compares with it belongs to its family, so that all values do. A NaN is
    // the result at once, whatever follows it.
    private XdmItem PickXpath4(ReadOnlySpan<XdmItem> items, XPathEvaluationContext context, XPathCollation collation)
    {
        var best = AggregateInput.Normalize(At(items, 0), context.Xsd11Floating);
        var count = items.Length;
        for (var i = 1; i < count && !Xpath4Comparison.IsNaN(in best); i++)
        {
            var item = AggregateInput.Normalize(At(items, i), context.Xsd11Floating);
            if (!Xpath4Comparison.TryCompare(in item, in best, context, collation, out var order))
            {
                // A NaN is not comparable with a value of another family, and it is the result all the same.
                if (!Xpath4Comparison.IsNaN(in item))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FORG0006);
                }

                best = item;
            }
            else if (Xpath4Comparison.IsNaN(in item) || ComparisonRelations.Holds(_better, order))
            {
                best = item;
            }
        }

        return best;
    }

    // A node is atomized on every read: the items of a call over a path are not atomized, those of the generic call already are.
    private static XdmItem At(ReadOnlySpan<XdmItem> items, int index) => XPathAtomization.AtomizeUntyped(items[index]);

    // The family of every item must be the one of the first, and the rank is the widest number: integer, decimal, float, or double.
    private Family Classify(ReadOnlySpan<XdmItem> items, out Rank rank)
    {
        rank = Rank.Integer;
        var family = FamilyOf(At(items, 0), _binaryOrdering);
        var count = items.Length;
        for (var i = 0; i < count; i++)
        {
            var item = At(items, i);
            // The temporal and binary types compare with their own type only: a date with a dateTime, or a hexBinary with a base64Binary, has no operator.
            if (
                FamilyOf(item, _binaryOrdering) != family
                || ((family == Family.Temporal || family == Family.Binary) && item.Kind != At(items, 0).Kind)
            )
            {
                throw XPathErrors.Exception(XPathErrorCodes.FORG0006);
            }

            if (family == Family.Numeric)
            {
                var itemRank = item.Kind switch
                {
                    XdmItemKind.XsInteger => Rank.Integer,
                    XdmItemKind.XsDecimal => Rank.Decimal,
                    XdmItemKind.XsFloat => Rank.Float,
                    _ => Rank.Double,
                };
                rank = rank > itemRank ? rank : itemRank;
            }
        }

        return family;
    }

    private static Family FamilyOf(in XdmItem item, bool binaryOrdering) =>
        item.Kind switch
        {
            XdmItemKind.XsInteger
            or XdmItemKind.XsDecimal
            or XdmItemKind.XsFloat
            or XdmItemKind.XsDouble
            or XdmItemKind.UntypedAtomic => Family.Numeric,
            XdmItemKind.XsString or XdmItemKind.AnyUri => Family.Text,
            XdmItemKind.Boolean => Family.Boolean,
            XdmItemKind.HexBinary or XdmItemKind.Base64Binary when binaryOrdering => Family.Binary,
            _ when TemporalAggregation.IsOrdered(in item) => Family.Temporal,
            _ => throw XPathErrors.Exception(XPathErrorCodes.FORG0006),
        };

    private XdmItem PickNumber(ReadOnlySpan<XdmItem> items, Rank rank, bool xsd11Floating)
    {
        var best = default(XdmItem);
        var seenNaN = false;
        var count = items.Length;
        for (var i = 0; i < count; i++)
        {
            var value = Promote(AggregateInput.Number(At(items, i), xsd11Floating), rank);
            if (IsNaN(in value))
            {
                seenNaN = true;
            }
            else if (best.Kind == XdmItemKind.None || NumericComparison.Compare(_better, value, best))
            {
                best = value;
            }
        }

        if (seenNaN)
        {
            return rank == Rank.Float ? XdmItem.FromFloat(float.NaN) : XdmItem.FromDouble(double.NaN);
        }

        return rank == Rank.Decimal && best.TryGetInteger(out var integer)
            ? XdmItem.FromDecimal(new XsdDecimal(integer, 0))
            : best;
    }

    // Promotion to the type of the widest number; integers and decimals compare exactly and need none.
    private static XdmItem Promote(in XdmItem item, Rank rank)
    {
        if (rank == Rank.Double && !item.TryGetDouble(out _) && NumericPromotion.TryToDouble(item, out var wide))
        {
            return XdmItem.FromDouble(wide);
        }

        if (rank == Rank.Float && !item.TryGetFloat(out _) && NumericPromotion.TryToSingle(item, out var narrow))
        {
            return XdmItem.FromFloat(narrow);
        }

        return item;
    }

    private static bool IsNaN(in XdmItem item) =>
        (item.TryGetDouble(out var wide) && double.IsNaN(wide))
        || (item.TryGetFloat(out var narrow) && float.IsNaN(narrow));

    private XdmItem PickText(ReadOnlySpan<XdmItem> items, XPathCollation collation)
    {
        var best = At(items, 0);
        var allUris = best.Kind == XdmItemKind.AnyUri;
        var count = items.Length;
        for (var i = 1; i < count; i++)
        {
            var item = At(items, i);
            allUris &= item.Kind == XdmItemKind.AnyUri;
            if (ComparisonRelations.Holds(_better, collation.Compare(TextOf(in item), TextOf(in best))))
            {
                best = item;
            }
        }

        // The selected item keeps its own type, a derived string type included; an xs:anyURI is promoted to xs:string
        // unless every value is an xs:anyURI, in which case the result stays an xs:anyURI (F&O 3.1, 14.4.3 and 14.4.4).
        return best.Kind == XdmItemKind.XsString || allUris ? best : XdmItem.FromString(TextOf(in best));
    }

    private static string TextOf(in XdmItem item) => item.TryGetString(out var value) ? value! : AnyUriOf(in item);

    private static string AnyUriOf(in XdmItem item)
    {
        _ = item.TryGetAnyUri(out var uri);
        return uri!;
    }

    private XdmItem PickTemporal(ReadOnlySpan<XdmItem> items, XPathEvaluationContext context)
    {
        var best = At(items, 0);
        var count = items.Length;
        for (var i = 1; i < count; i++)
        {
            var item = At(items, i);
            if (TemporalAggregation.TryCompare(_better, item, best, context, out var holds) && holds)
            {
                best = item;
            }
        }

        return best;
    }

    private XdmItem PickBinary(ReadOnlySpan<XdmItem> items)
    {
        var best = At(items, 0);
        var count = items.Length;
        for (var i = 1; i < count; i++)
        {
            var item = At(items, i);
            if (EqualityComparison.CompareBinary(_better, item, best))
            {
                best = item;
            }
        }

        return best;
    }

    private XdmItem PickBoolean(ReadOnlySpan<XdmItem> items)
    {
        var best = At(items, 0);
        var count = items.Length;
        for (var i = 1; i < count; i++)
        {
            var item = At(items, i);
            if (BooleanComparison.Compare(_better, item, best))
            {
                best = item;
            }
        }

        return best;
    }

    // The call over a collation other than the codepoint collation: the span function with the collation in hand.
    private sealed class Collated(ExtremumFunction owner, XPathCollation collation) : IItemSpanFunction
    {
        public XdmSequence InvokeOver(XPathEvaluationContext context, ReadOnlySpan<XdmItem> items) =>
            owner.Pick(items, context, collation);
    }

    // The promotion order of XPath 2.0, B.1: the rank of a sequence is the rank of its widest number.
    private enum Rank
    {
        Integer,
        Decimal,
        Float,
        Double,
    }

    private enum Family
    {
        Numeric,
        Text,
        Temporal,
        Boolean,
        Binary,
    }
}
