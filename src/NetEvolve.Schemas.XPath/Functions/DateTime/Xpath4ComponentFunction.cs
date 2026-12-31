namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The component and timezone extraction functions named after <c>xs:dateTime</c> as XPath 4.0 defines them, such as
/// <c>fn:year-from-dateTime($value as (xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?)</c>:
/// the component of the local value, or the empty sequence when the value has no such component or the argument is empty.
/// </summary>
/// <remarks>
/// The components of a value are those of its type: an <c>xs:date</c> has year, month, and day; an <c>xs:time</c> has hours, minutes, and
/// seconds; the Gregorian types have the parts of their name. The timezone is a component of every type, and the empty sequence when the
/// value has none.
/// </remarks>
internal sealed class Xpath4ComponentFunction : Xpath4DateTimeFunction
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

    private readonly DateTimeComponent _component;

    /// <summary>Initializes a new instance of the <see cref="Xpath4ComponentFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="component">The component that the function reads.</param>
    public Xpath4ComponentFunction(string localName, DateTimeComponent component)
        : base(localName, 1, 1, [OptionalAtomic]) => _component = component;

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
        var component = Extract(in value, in year);
        if (component.Kind != XdmItemKind.None)
        {
            invocation.Result = XdmSequence.Create(component);
        }

        return XPathEvaluationStatus.Ok;
    }

    private XdmItem Extract(in XsdDateTime value, in XdmItem year)
    {
        var kind = value.Kind;
        var hasDate = kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Date;
        var hasTime = kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Time;
        switch (_component)
        {
            case DateTimeComponent.Year:
                return hasDate || kind is XsdDateTimeKind.GYear or XsdDateTimeKind.GYearMonth ? year : default;
            case DateTimeComponent.Month:
                return
                    hasDate || kind is XsdDateTimeKind.GYearMonth or XsdDateTimeKind.GMonth or XsdDateTimeKind.GMonthDay
                    ? XdmItem.FromInteger(value.Month)
                    : default;
            case DateTimeComponent.Day:
                return hasDate || kind is XsdDateTimeKind.GMonthDay or XsdDateTimeKind.GDay
                    ? XdmItem.FromInteger(value.Day)
                    : default;
            case DateTimeComponent.Hours:
                return hasTime ? XdmItem.FromInteger(value.Hour) : default;
            case DateTimeComponent.Minutes:
                return hasTime ? XdmItem.FromInteger(value.Minute) : default;
            case DateTimeComponent.Seconds:
                return hasTime ? XdmItem.FromDecimal(value.Second) : default;
            default:
                return DateTimeValues.Timezone(in value);
        }
    }
}
