namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using System;
using System.Collections.Generic;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The base of the date, time, and duration functions that Functions and Operators 4.0 adds to the <c>fn</c> namespace (qt4cg/qtspecs
/// commit f0c99407, 2026-12-15): each one is visible in XPath 4.0 only (#50, #3333).
/// </summary>
/// <remarks>
/// Limitation: a function whose parameter is a choice of date and time types takes it as <c>xs:anyAtomicType?</c> and reads the kind of the
/// item itself, so an item of another type is XPTY0004 and an <c>xs:untypedAtomic</c> item is cast to the first member type that accepts its
/// lexical form, in the order of the signature; none that does is FORG0001.
/// </remarks>
internal abstract class Xpath4DateTimeFunction : DateTimeFunction
{
    /// <summary>Initializes a new instance of the <see cref="Xpath4DateTimeFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments.</param>
    /// <param name="parameters">The declared parameter types.</param>
    protected Xpath4DateTimeFunction(
        string localName,
        int minArity,
        int maxArity,
        IReadOnlyList<XPathParameterType> parameters
    )
        : base(localName, minArity, maxArity, parameters) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <summary>Gets <c>xs:anyAtomicType?</c>, the parameter type of a function that reads the type of its argument itself.</summary>
    protected static XPathParameterType OptionalAtomic => new(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne);

    private static XPathParameterType OneInteger => new(XPathItemType.Integer, Occurrence.ZeroOrOne);

    /// <summary>Coerces a value to <c>xs:integer?</c> as the coercion rules of XPath 4.0 do for a field: a node is atomized, an untyped value is cast, and a decimal without a fraction is an integer, which a double or a float is not.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="field">The value.</param>
    /// <param name="value">The integer when the result is <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when the value is the empty sequence.</returns>
    /// <exception cref="Errors.XPathException">The value is not an integer (XPTY0004), or an untyped value is no integer (FORG0001).</exception>
    protected static bool TryCoerceInteger(XPathEvaluationContext context, XdmSequence field, out BigInteger value)
    {
        value = default;
        if (field.IsEmpty)
        {
            return false;
        }

        if (field.Count == 1 && field[0].TryGetDecimal(out var number))
        {
            var integral = DecimalArithmetic.ToBigInteger(number);
            if (integral.Success && new XsdDecimal(integral.Value, 0).CompareTo(number) == 0)
            {
                field = XdmSequence.Create(XdmItem.FromBigInteger(integral.Value));
            }
        }

        var converted = FunctionConversion.Convert(in field, OneInteger, context.Annotations, context.Limits, context);
        return !converted.IsEmpty
            && (
                converted[0].TryGetBigInteger(out value) ? true : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004)
            );
    }

    /// <summary>Reads a date and time argument of one of the given kinds.</summary>
    /// <param name="item">The atomized argument.</param>
    /// <param name="members">The accepted kinds in the order of the signature, which is also the order in which an untyped value is tried.</param>
    /// <returns>The item, of one of the kinds.</returns>
    /// <exception cref="Errors.XPathException">The item is of another type (XPTY0004), or an untyped value has no lexical form of a member (FORG0001).</exception>
    protected static XdmItem ReadTemporal(in XdmItem item, XsdDateTimeKind[] members)
    {
        if (item.Kind == XdmItemKind.UntypedAtomic)
        {
            _ = item.TryGetUntypedAtomic(out var lexical);
            for (var i = 0; i < members.Length; i++)
            {
                try
                {
                    // The functions of this class exist under XPath 4.0 only, which reads the year 0000 as a year (#3566).
                    return UntypedAtomicCast.Cast(lexical!, TypeOf(members[i]), false, true);
                }
                catch (XPathException)
                {
                    // The next member type may accept the lexical form.
                }
            }

            throw XPathErrors.Exception(XPathErrorCodes.FORG0001);
        }

        if (item.Kind is < XdmItemKind.DateTime or > XdmItemKind.GMonth)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var kind = KindOf(item.Kind);
        for (var i = 0; i < members.Length; i++)
        {
            if (members[i] == kind)
            {
                return item;
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    /// <summary>Gets the value of a date and time item, within the cap or beyond it.</summary>
    /// <param name="item">The item.</param>
    /// <param name="year">The year as an <c>xs:integer</c> item.</param>
    /// <returns>The value; for an item beyond the cap, the value with the year reduced into the 400-year cycle.</returns>
    protected static XsdDateTime ReadValue(in XdmItem item, out XdmItem year)
    {
        if (item.IsBeyondCap)
        {
            _ = item.TryGetBigTemporal(out var big);
            year = XdmItem.FromBigInteger(big.Year);
            return big.Reduced;
        }

        _ = item.TryGetTemporal(out var value);
        year = XdmItem.FromInteger(value.Year);
        return value;
    }

    private static XdmTypeId TypeOf(XsdDateTimeKind kind) =>
        XdmTypes.Get(
            kind switch
            {
                XsdDateTimeKind.DateTime => "dateTime",
                XsdDateTimeKind.Date => "date",
                XsdDateTimeKind.Time => "time",
                XsdDateTimeKind.GYear => "gYear",
                XsdDateTimeKind.GYearMonth => "gYearMonth",
                XsdDateTimeKind.GMonth => "gMonth",
                XsdDateTimeKind.GMonthDay => "gMonthDay",
                _ => "gDay",
            }
        );

    private static XsdDateTimeKind KindOf(XdmItemKind kind) =>
        kind switch
        {
            XdmItemKind.DateTime => XsdDateTimeKind.DateTime,
            XdmItemKind.Date => XsdDateTimeKind.Date,
            XdmItemKind.Time => XsdDateTimeKind.Time,
            XdmItemKind.GYear => XsdDateTimeKind.GYear,
            XdmItemKind.GYearMonth => XsdDateTimeKind.GYearMonth,
            XdmItemKind.GMonth => XsdDateTimeKind.GMonth,
            XdmItemKind.GMonthDay => XsdDateTimeKind.GMonthDay,
            _ => XsdDateTimeKind.GDay,
        };
}
