namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using System;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Formatting.Dates;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:civil-timezone($value as xs:dateTime, $place as xs:string?) as xs:dayTimeDuration</c> (Functions and Operators 4.0): the
/// offset from UTC in use at a place, an IANA time zone name, at the instant of the value.
/// </summary>
/// <remarks>
/// <para>
/// The time zone rules are those of the platform (<see cref="TimeZoneInfo"/>), so they can differ between hosts and no data is
/// shipped. Where the platform does not resolve IANA names (.NET Framework on Windows, invariant globalization on Windows) a named
/// place raises FODT0004, as does a value outside the years 1 to 9999.
/// </para>
/// <para>
/// The default place is implementation-defined: it is the place whose civil time is the implicit timezone, so an absent
/// <c>$place</c> gives the implicit timezone and the result does not depend on the zone of the host.
/// </para>
/// </remarks>
internal sealed class CivilTimezoneFunction : DateTimeFunction
{
    /// <summary>Initializes a new instance of the <see cref="CivilTimezoneFunction"/> class.</summary>
    public CivilTimezoneFunction()
        : base(
            "civil-timezone",
            1,
            2,
            [
                new XPathParameterType(XPathItemType.DateTime, Occurrence.ExactlyOne),
                new XPathParameterType(XPathItemType.String, Occurrence.ZeroOrOne),
            ]
        ) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">No time zone information is available for the value and the place (FODT0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var implicitMinutes = invocation.Context.ImplicitTimezoneMinutes;
        var arguments = invocation.Arguments;
        var minutes =
            arguments.Length == 1 || arguments[1].IsEmpty
                ? implicitMinutes
                : OffsetAt(arguments[0][0], arguments[1][0], implicitMinutes, YearNumbering.Xsd11);
        invocation.Result = XdmSequence.Create(DateTimeValues.TimezoneItem(minutes));
        return XPathEvaluationStatus.Ok;
    }

    private static int OffsetAt(in XdmItem item, in XdmItem placeItem, int implicitMinutes, bool xsd11)
    {
        _ = placeItem.TryGetString(out var text);
        var place = text!;

        // A rooted or relative path is no IANA name; some platforms would read it as a file. A name with a space is a Windows zone
        // name, which some platforms resolve and report as an IANA name.
        if (
            place.Length > 0
            && place[0] != '/'
            && place.AsSpan().IndexOf(' ') < 0
            && place.IndexOf("..", StringComparison.Ordinal) < 0
            && DatePlace.TryFind(place, out var zone, out _, out _)
#if NET
            // Windows resolves its own zone names too.
            && zone!.HasIanaId
#endif
            && item.TryGetDateTime(out var value)
        )
        {
            if (value.TimezoneOffsetMinutes is null)
            {
                value = DateTimeValues.Adjust(in value, implicitMinutes, xsd11);
            }

            var utc = DateTimeValues.Adjust(in value, 0, xsd11);
            if (utc.Year is >= 1 and <= 9999)
            {
                var instant = new DateTimeOffset(
                    (int)utc.Year,
                    utc.Month,
                    utc.Day,
                    utc.Hour,
                    utc.Minute,
                    0,
                    TimeSpan.Zero
                );
                return (int)zone!.GetUtcOffset(instant).TotalMinutes;
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.FODT0004);
    }
}
