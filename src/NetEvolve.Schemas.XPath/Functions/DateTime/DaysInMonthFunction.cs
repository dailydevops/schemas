namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:days-in-month($value as (xs:dateTime | xs:date | xs:gYearMonth)?) as xs:integer?</c>: the number of days in the month of the local
/// value. A year is a leap year when it is divisible by 4 and not by 100, or divisible by 400; the Gregorian calendar is applied to every
/// year, and the year 0000 is a leap year.
/// </summary>
internal sealed class DaysInMonthFunction : Xpath4DateTimeFunction
{
    private static readonly XsdDateTimeKind[] Members =
    [
        XsdDateTimeKind.DateTime,
        XsdDateTimeKind.Date,
        XsdDateTimeKind.GYearMonth,
    ];

    /// <summary>Initializes a new instance of the <see cref="DaysInMonthFunction"/> class.</summary>
    public DaysInMonthFunction()
        : base("days-in-month", 1, 1, [OptionalAtomic]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            var item = ReadTemporal(argument[0], Members);
            // The 400-year cycle of the Gregorian calendar repeats the leap years, so a year beyond the cap is reduced into it.
            var value = ReadValue(in item, out _);
            invocation.Result = XdmSequence.Create(
                XdmItem.FromInteger(XsdDateTime.DaysInMonth(value.Year, value.Month))
            );
        }

        return XPathEvaluationStatus.Ok;
    }
}
