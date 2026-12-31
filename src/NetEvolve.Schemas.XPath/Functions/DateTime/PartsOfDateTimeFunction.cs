namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:parts-of-dateTime($value as (xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?)
/// as fn:dateTime-record?</c>: the components of the local value as a record with the fields <c>year</c>, <c>month</c>, <c>day</c>,
/// <c>hours</c>, <c>minutes</c>, <c>seconds</c>, and <c>timezone</c>. A field of a component that the value does not have is the empty
/// sequence, and so is the timezone of a value without one.
/// </summary>
internal sealed class PartsOfDateTimeFunction : Xpath4DateTimeFunction
{
    private static readonly XsdDateTimeKind[] Members =
    [
        XsdDateTimeKind.DateTime,
        XsdDateTimeKind.Date,
        XsdDateTimeKind.Time,
        XsdDateTimeKind.GYear,
        XsdDateTimeKind.GYearMonth,
        XsdDateTimeKind.GMonth,
        XsdDateTimeKind.GMonthDay,
        XsdDateTimeKind.GDay,
    ];

    private static readonly XdmItem Year = XdmItem.FromString("year");
    private static readonly XdmItem Month = XdmItem.FromString("month");
    private static readonly XdmItem Day = XdmItem.FromString("day");
    private static readonly XdmItem Hours = XdmItem.FromString("hours");
    private static readonly XdmItem Minutes = XdmItem.FromString("minutes");
    private static readonly XdmItem Seconds = XdmItem.FromString("seconds");
    private static readonly XdmItem Timezone = XdmItem.FromString("timezone");

    /// <summary>Initializes a new instance of the <see cref="PartsOfDateTimeFunction"/> class.</summary>
    public PartsOfDateTimeFunction()
        : base("parts-of-dateTime", 1, 1, [OptionalAtomic]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        var item = ReadTemporal(argument[0], Members);
        var value = ReadValue(in item, out var year);
        var kind = value.Kind;
        var hasDate = kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Date;
        var hasTime = kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Time;
        var hasYear = hasDate || kind is XsdDateTimeKind.GYear or XsdDateTimeKind.GYearMonth;
        var hasMonth =
            hasDate || kind is XsdDateTimeKind.GYearMonth or XsdDateTimeKind.GMonth or XsdDateTimeKind.GMonthDay;
        var hasDay = hasDate || kind is XsdDateTimeKind.GMonthDay or XsdDateTimeKind.GDay;

        var map = XdmMap
            .Empty.Put(Year, hasYear ? XdmSequence.Create(year) : XdmSequence.Empty)
            .Put(Month, hasMonth ? XdmSequence.Create(XdmItem.FromInteger(value.Month)) : XdmSequence.Empty)
            .Put(Day, hasDay ? XdmSequence.Create(XdmItem.FromInteger(value.Day)) : XdmSequence.Empty)
            .Put(Hours, hasTime ? XdmSequence.Create(XdmItem.FromInteger(value.Hour)) : XdmSequence.Empty)
            .Put(Minutes, hasTime ? XdmSequence.Create(XdmItem.FromInteger(value.Minute)) : XdmSequence.Empty)
            .Put(Seconds, hasTime ? XdmSequence.Create(XdmItem.FromDecimal(value.Second)) : XdmSequence.Empty)
            .Put(
                Timezone,
                value.TimezoneOffsetMinutes is { } minutes
                    ? XdmSequence.Create(DateTimeValues.TimezoneItem(minutes))
                    : XdmSequence.Empty
            );

        // The record is labeled, so that it is an instance of fn:dateTime-record; a function that changes it (map:remove) gives an unlabeled map.
        invocation.Result = BuiltInRecordTypes.TryGet(RecordName, out var record)
            ? map.WithLabel(record).ToSequence()
            : map.ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    /// <summary>Gets the name of the record type of the result and of the argument of <c>fn:build-dateTime</c>.</summary>
    internal static XPathQName RecordName { get; } = new(FunctionNamespace, "dateTime-record");
}
