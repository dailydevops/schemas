namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using System;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:build-dateTime($value as fn:dateTime-record?) as (xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?</c>:
/// the inverse of <c>fn:parts-of-dateTime</c>. The type of the result follows from the fields that are not empty; with all seven fields it
/// is an <c>xs:dateTimeStamp</c>.
/// </summary>
/// <remarks>
/// <para>
/// The argument is a map, and the fields are coerced one by one, as the coercion rules of XPath 4.0 do for the record type: a node is
/// atomized, an untyped value is cast, a field that is absent is the empty sequence, and a key other than the seven fields is XPTY0004. An
/// integer field takes an <c>xs:decimal</c> value that has no fraction, but no <c>xs:double</c> or <c>xs:float</c>; <c>seconds</c> takes any
/// number (NaN and the infinities are FOCA0002); <c>timezone</c> takes an <c>xs:duration</c> that has no months.
/// </para>
/// <para>
/// The errors are checked in this order: a field set that no type has is FODT0005, a timezone outside the range of -PT14H to PT14H or with
/// a fraction of a minute is FODT0003, any other field outside its range is FORG0001. A year of more than 17 digits is FODT0001, because the
/// datatype layer does not support it. Limitation: the year is kept as given, in the numbering of XML Schema 1.1 and of the draft (the year
/// before 0001 is 0000), which the lexical form of the cast constructors of the library does not accept.
/// </para>
/// </remarks>
internal sealed class BuildDateTimeFunction : Xpath4DateTimeFunction
{
    private const long MaxYear = 99_999_999_999_999_999;

    private static readonly string[] Names = ["year", "month", "day", "hours", "minutes", "seconds", "timezone"];

    private static readonly XdmTypeId DateTimeStamp = XdmTypes.Get("dateTimeStamp");

    private static readonly XPathParameterType OneInteger = new(XPathItemType.Integer, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType OneDecimal = new(XPathItemType.Decimal, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType OneDayTime = new(XPathItemType.DayTimeDuration, Occurrence.ZeroOrOne);

    /// <summary>Initializes a new instance of the <see cref="BuildDateTimeFunction"/> class.</summary>
    public BuildDateTimeFunction()
        : base("build-dateTime", 1, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        if (!XdmMap.TryRead(argument, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        CheckKeys(map!);
        var context = invocation.Context;
        var hasYear = TryReadInteger(context, map!, "year", out var year);
        var hasMonth = TryReadInteger(context, map!, "month", out var month);
        var hasDay = TryReadInteger(context, map!, "day", out var day);
        var hasHours = TryReadInteger(context, map!, "hours", out var hours);
        var hasMinutes = TryReadInteger(context, map!, "minutes", out var minutes);
        var hasSeconds = TryReadSeconds(context, map!, out var seconds);
        var hasTimezone = TryReadTimezone(context, map!, out var timezone);

        var kind = KindOf(hasYear, hasMonth, hasDay, hasHours, hasMinutes, hasSeconds);
        int? offset = null;
        if (hasTimezone)
        {
            offset = DateTimeValues.TryGetTimezoneMinutes(in timezone, out var minutesOfOffset)
                ? minutesOfOffset
                : throw XPathErrors.Exception(XPathErrorCodes.FODT0003);
        }

        if (hasYear && (year > MaxYear || year < -MaxYear))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODT0001);
        }

        var yearValue = hasYear ? (long)year : 0;
        var monthValue = Check(month, hasMonth, 1, 12);
        var dayValue = Check(day, hasDay, 1, DaysAllowed(kind, hasYear, yearValue, monthValue));
        var hourValue = Check(hours, hasHours, 0, 23);
        var minuteValue = Check(minutes, hasMinutes, 0, 59);
        if (hasSeconds && (seconds.Sign < 0 || seconds.CompareTo(new XsdDecimal(60, 0)) >= 0))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FORG0001);
        }

        var value = XsdDateTime.Create(
            kind,
            yearValue,
            monthValue,
            dayValue,
            hourValue,
            minuteValue,
            hasSeconds ? seconds : XsdDecimal.Zero,
            offset
        );
        var result = XdmItem.FromTemporal(value);
        invocation.Result = XdmSequence.Create(
            kind == XsdDateTimeKind.DateTime && offset is not null ? result.WithTypeId(DateTimeStamp) : result
        );
        return XPathEvaluationStatus.Ok;
    }

    private static XsdDateTimeKind KindOf(bool year, bool month, bool day, bool hours, bool minutes, bool seconds)
    {
        var time = hours && minutes && seconds;
        if (!hours && !minutes && !seconds)
        {
            if (year && month && day)
            {
                return XsdDateTimeKind.Date;
            }

            if (year && !month && !day)
            {
                return XsdDateTimeKind.GYear;
            }

            if (year && month && !day)
            {
                return XsdDateTimeKind.GYearMonth;
            }

            if (!year && month && !day)
            {
                return XsdDateTimeKind.GMonth;
            }

            if (!year && month && day)
            {
                return XsdDateTimeKind.GMonthDay;
            }

            if (!year && !month && day)
            {
                return XsdDateTimeKind.GDay;
            }
        }
        else if (time)
        {
            if (year && month && day)
            {
                return XsdDateTimeKind.DateTime;
            }

            if (!year && !month && !day)
            {
                return XsdDateTimeKind.Time;
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.FODT0005);
    }

    // The number of days a day may have: a month with no year allows the days of a leap year, as the value space of xs:gMonthDay does.
    private static int DaysAllowed(XsdDateTimeKind kind, bool hasYear, long year, int month) =>
        kind switch
        {
            XsdDateTimeKind.GDay => 31,
            XsdDateTimeKind.GMonthDay => XsdDateTime.DaysInMonth(0, month),
            _ => hasYear ? XsdDateTime.DaysInMonth(year, month) : 31,
        };

    private static int Check(BigInteger value, bool present, int minimum, int maximum)
    {
        if (!present)
        {
            return 0;
        }

        return value < minimum || value > maximum ? throw XPathErrors.Exception(XPathErrorCodes.FORG0001) : (int)value;
    }

    private static void CheckKeys(XdmMap map)
    {
        foreach (var entry in map.Entries())
        {
            if (!entry.Key.TryGetString(out var name) || Array.IndexOf(Names, name) < 0)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }
    }

    private static XdmSequence Field(XdmMap map, string name) =>
        map.TryGet(XdmItem.FromString(name), out var values) ? values : XdmSequence.Empty;

    private static XdmSequence Convert(XPathEvaluationContext context, in XdmSequence field, XPathParameterType type) =>
        FunctionConversion.Convert(in field, type, context.Annotations, context.Limits, context);

    private static bool TryReadInteger(XPathEvaluationContext context, XdmMap map, string name, out BigInteger value)
    {
        value = default;
        var field = Field(map, name);
        if (field.IsEmpty)
        {
            return false;
        }

        // A decimal without a fraction is an integer; a double or a float is not.
        if (field.Count == 1 && field[0].TryGetDecimal(out var number))
        {
            var integral = DecimalArithmetic.ToBigInteger(number);
            if (integral.Success && new XsdDecimal(integral.Value, 0).CompareTo(number) == 0)
            {
                field = XdmSequence.Create(XdmItem.FromBigInteger(integral.Value));
            }
        }

        var converted = Convert(context, in field, OneInteger);
        return !converted.IsEmpty && converted[0].TryGetBigInteger(out value)
            ? true
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static bool TryReadSeconds(XPathEvaluationContext context, XdmMap map, out XsdDecimal value)
    {
        value = default;
        var field = Field(map, "seconds");
        if (field.IsEmpty)
        {
            return false;
        }

        // A double or a float is converted to xs:decimal; NaN and the infinities cannot be.
        if (field.Count == 1 && TryGetFloating(field[0], out var floating))
        {
            var converted = DecimalArithmetic.FromDouble(floating);
            field = converted.Success
                ? XdmSequence.Create(XdmItem.FromDecimal(converted.Value))
                : throw XPathErrors.Exception(XPathErrorCodes.FOCA0002);
        }

        var checkedField = Convert(context, in field, OneDecimal);
        if (checkedField.IsEmpty)
        {
            return false;
        }

        if (checkedField[0].TryGetInteger(out var integer))
        {
            value = new XsdDecimal(integer, 0);
            return true;
        }

        return checkedField[0].TryGetDecimal(out value) ? true : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static bool TryGetFloating(in XdmItem item, out double value)
    {
        if (item.TryGetFloat(out var narrow))
        {
            value = narrow;
            return true;
        }

        return item.TryGetDouble(out value);
    }

    private static bool TryReadTimezone(XPathEvaluationContext context, XdmMap map, out XsdDuration value)
    {
        value = default;
        var field = Field(map, "timezone");
        if (field.IsEmpty)
        {
            return false;
        }

        // An xs:duration or xs:yearMonthDuration value without months is an xs:dayTimeDuration.
        if (field.Count == 1 && field[0].Kind is XdmItemKind.Duration or XdmItemKind.YearMonthDuration)
        {
            if (field[0].IsBeyondCap)
            {
                _ = field[0].TryGetBigDuration(out var big);
                throw XPathErrors.Exception(big.Months != 0 ? XPathErrorCodes.XPTY0004 : XPathErrorCodes.FODT0003);
            }

            _ = field[0].TryGetDuration(out var duration);
            field =
                duration.Months == 0
                    ? XdmSequence.Create(XdmItem.FromDuration(duration, DurationKind.DayTime))
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var converted = Convert(context, in field, OneDayTime);
        if (converted.IsEmpty)
        {
            return false;
        }

        if (converted[0].IsBeyondCap)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODT0003);
        }

        return converted[0].TryGetDuration(out value) ? true : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
