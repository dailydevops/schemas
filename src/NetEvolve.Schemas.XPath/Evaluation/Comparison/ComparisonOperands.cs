namespace NetEvolve.Schemas.XPath.Evaluation.Comparison;

using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The operand preparation of the comparisons (XPath 2.0, 3.5.1 and 3.5.2): the single item of a value comparison with its
/// <c>xs:untypedAtomic</c> cast to <c>xs:string</c>, and the casts of a pair of a general comparison.
/// </summary>
/// <remarks>
/// XPath 1.0 compatibility mode, which converts the operands of a general comparison to a boolean, a number, or a string, is not applied here:
/// its node is <see cref="Compatibility.CompatibilityGeneralComparisonNode"/>.
/// </remarks>
internal static class ComparisonOperands
{
    /// <summary>Checks that an atomized operand of a value comparison is one item, and casts it when it is <c>xs:untypedAtomic</c>.</summary>
    /// <param name="atomized">The atomized operand, not empty.</param>
    /// <returns>The item, an <c>xs:string</c> when the operand was <c>xs:untypedAtomic</c>.</returns>
    /// <exception cref="XPathException">The operand has more than one item (XPTY0004).</exception>
    public static XdmItem ValueOperand(in XdmSequence atomized)
    {
        if (atomized.Count != 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var item = atomized[0];
        return item.TryGetUntypedAtomic(out var lexical) ? XdmItem.FromString(lexical!) : item;
    }

    /// <summary>Casts the <c>xs:untypedAtomic</c> items of a pair of a general comparison by the rules of XPath 2.0, 3.5.2.</summary>
    /// <param name="left">The left item, replaced when it is <c>xs:untypedAtomic</c>.</param>
    /// <param name="right">The right item, replaced when it is <c>xs:untypedAtomic</c>.</param>
    /// <param name="unboundedTemporal">Whether an untyped date, time, or duration beyond the cap is kept.</param>
    /// <param name="xsd11Floating">Whether <c>+INF</c> is a float and a double (XPath 4.0).</param>
    /// <param name="namespaces">The namespaces of the static context that resolve the prefix of an untyped value compared with an <c>xs:QName</c> (XPath 3.0); <see langword="null"/> when that comparison is a type error, as in XPath 2.0.</param>
    /// <param name="exactNumbers">Whether the rules of XPath 4.0 apply to a number: the value is cast to the primitive type of the number (<c>xs:decimal</c> for an integer), and to <c>xs:double</c> when that fails.</param>
    /// <remarks>
    /// Two <c>xs:untypedAtomic</c> items become strings. One against another type is cast to <c>xs:double</c> for a number, and to the
    /// type of the other item otherwise (<c>xs:string</c> for a string, the primitive type for a type derived from it). An <c>xs:QName</c>
    /// takes the cast with the namespaces of the static context, which an unbound prefix (FONS0004) or a bad name (FORG0001) fails.
    /// </remarks>
    /// <exception cref="XPathException">The text is not a value of the type it is cast to (FORG0001), or the other item has a type without a cast (XPTY0004).</exception>
    public static void CastUntypedAtomic(
        ref XdmItem left,
        ref XdmItem right,
        bool unboundedTemporal = false,
        bool xsd11Floating = false,
        INamespaceContext? namespaces = null,
        bool exactNumbers = false
    )
    {
        var leftUntyped = left.TryGetUntypedAtomic(out var leftText);
        var rightUntyped = right.TryGetUntypedAtomic(out var rightText);
        if (leftUntyped && rightUntyped)
        {
            left = XdmItem.FromString(leftText!);
            right = XdmItem.FromString(rightText!);
        }
        else if (leftUntyped)
        {
            left = CastLike(leftText!, in right, unboundedTemporal, xsd11Floating, namespaces, exactNumbers);
        }
        else if (rightUntyped)
        {
            right = CastLike(rightText!, in left, unboundedTemporal, xsd11Floating, namespaces, exactNumbers);
        }
    }

    // The Gregorian and binary types have no XPathItemType: their primitive type id goes straight to the casting table.
    private static XdmItem CastLike(
        string lexical,
        in XdmItem other,
        bool unboundedTemporal,
        bool xsd11Floating,
        INamespaceContext? namespaces,
        bool exactNumbers
    ) =>
        other.Kind is >= XdmItemKind.GYearMonth and <= XdmItemKind.Base64Binary
            ? UntypedAtomicCast.Cast(lexical, other.TypeId, unboundedTemporal, xsd11Floating)
        : other.Kind == XdmItemKind.QName && namespaces is not null ? CastToQName(lexical, namespaces)
        : exactNumbers && other.Kind is XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsFloat
            ? CastToNumber(lexical, in other, xsd11Floating)
        : UntypedAtomicCast.Cast(lexical, TargetOf(other), unboundedTemporal, xsd11Floating);

    // XPath 3.0, 3.7.2: the untyped value is cast to xs:QName with the in-scope namespaces of the expression.
    private static XdmItem CastToQName(string lexical, INamespaceContext namespaces)
    {
        var status = CastingCatalog.Default.Table.TryCast(
            XdmItem.FromUntypedAtomic(lexical),
            XdmTypes.Get("QName"),
            namespaces,
            out var result
        );
        return status == CastStatus.Ok ? result : throw XPathErrors.Exception(status.ToErrorCode());
    }

    /// <summary>Casts an untyped value that is compared with a number under XPath 4.0: to the primitive type of the number, and to <c>xs:double</c> when that fails.</summary>
    /// <param name="lexical">The lexical form.</param>
    /// <param name="other">The number: an integer, decimal, float, or double.</param>
    /// <param name="xsd11Floating">Whether <c>+INF</c> is a float and a double.</param>
    /// <returns>The number.</returns>
    /// <exception cref="XPathException">The lexical form is no <c>xs:double</c> either (FORG0001).</exception>
    internal static XdmItem CastToNumber(string lexical, in XdmItem other, bool xsd11Floating)
    {
        var primitive =
            other.Kind == XdmItemKind.XsFloat ? XdmTypeId.XsFloat
            : other.Kind == XdmItemKind.XsDouble ? XdmTypeId.XsDouble
            : XdmTypeId.XsDecimal;
        return UntypedAtomicCast.TryCast(lexical, primitive, out var cast, xsd11Floating)
            ? cast
            : UntypedAtomicCast.Cast(lexical, XdmTypeId.XsDouble, xsd11Floating: xsd11Floating);
    }

    // The kind of an item is its primitive type, and the two duration types keep their own cast (XPath 2.0, 3.5.2).
    private static XPathItemType TargetOf(in XdmItem other) =>
        other.Kind switch
        {
            XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsFloat or XdmItemKind.XsDouble =>
                XPathItemType.Double,
            XdmItemKind.XsString => XPathItemType.String,
            XdmItemKind.Boolean => XPathItemType.Boolean,
            XdmItemKind.AnyUri => XPathItemType.AnyUri,
            XdmItemKind.DateTime => XPathItemType.DateTime,
            XdmItemKind.Date => XPathItemType.Date,
            XdmItemKind.Time => XPathItemType.Time,
            XdmItemKind.Duration => XPathItemType.Duration,
            XdmItemKind.YearMonthDuration => XPathItemType.YearMonthDuration,
            XdmItemKind.DayTimeDuration => XPathItemType.DayTimeDuration,
            _ => throw XPathErrors.Exception(XPathErrorCodes.XPTY0004),
        };
}
