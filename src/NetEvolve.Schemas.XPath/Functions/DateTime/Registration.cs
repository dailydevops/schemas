namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the date and time group: its module initializer stages <see cref="Register"/> into the default catalog
/// (#123, AP8, option B), so no shared list names the group. The group holds the component extraction functions, the timezone
/// adjustment functions, the context functions that read the current date and time, <c>parse-ietf-date</c>, and the functions of XPath 4.0 for durations in seconds,
/// Unix time, the parts of a date and time, and the length of a month.
/// </summary>
/// <remarks>
/// Limitation: the context functions live in this folder because the work package owns it; the design names a <c>Functions/Context</c> group for them.
/// </remarks>
internal static class Registration
{
    // Decision (#123, AP8, option B): a library registers its function groups through a module initializer, so CA2255 is suppressed in this file, once, and not in any other.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => FunctionCatalog.Default.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the functions of the group.</summary>
    /// <param name="builder">The catalog builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    internal static void Register(FunctionCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The component and timezone functions named after xs:dateTime also take the other date and time types in XPath 4.0 (PR1481). The
        // context of XPath 4.0 also finds the functions of XPath 3.1, and the first match wins, so these come before them.
        builder.Add(new Xpath4ComponentFunction("year-from-dateTime", DateTimeComponent.Year));
        builder.Add(new Xpath4ComponentFunction("month-from-dateTime", DateTimeComponent.Month));
        builder.Add(new Xpath4ComponentFunction("day-from-dateTime", DateTimeComponent.Day));
        builder.Add(new Xpath4ComponentFunction("hours-from-dateTime", DateTimeComponent.Hours));
        builder.Add(new Xpath4ComponentFunction("minutes-from-dateTime", DateTimeComponent.Minutes));
        builder.Add(new Xpath4ComponentFunction("seconds-from-dateTime", DateTimeComponent.Seconds));
        builder.Add(new Xpath4ComponentFunction("timezone-from-dateTime", DateTimeComponent.Timezone));

        builder.Add(new YearFromDateTimeFunction());
        builder.Add(new MonthFromDateTimeFunction());
        builder.Add(new DayFromDateTimeFunction());
        builder.Add(new HoursFromDateTimeFunction());
        builder.Add(new MinutesFromDateTimeFunction());
        builder.Add(new SecondsFromDateTimeFunction());
        builder.Add(new TimezoneFromDateTimeFunction());
        builder.Add(new YearFromDateFunction());
        builder.Add(new MonthFromDateFunction());
        builder.Add(new DayFromDateFunction());
        builder.Add(new TimezoneFromDateFunction());
        builder.Add(new HoursFromTimeFunction());
        builder.Add(new MinutesFromTimeFunction());
        builder.Add(new SecondsFromTimeFunction());
        builder.Add(new TimezoneFromTimeFunction());
        builder.Add(new YearsFromDurationFunction());
        builder.Add(new MonthsFromDurationFunction());
        builder.Add(new DaysFromDurationFunction());
        builder.Add(new HoursFromDurationFunction());
        builder.Add(new MinutesFromDurationFunction());
        builder.Add(new SecondsFromDurationFunction());
        builder.Add(new AdjustDateTimeToTimezoneFunction());
        builder.Add(new AdjustDateToTimezoneFunction());
        builder.Add(new AdjustTimeToTimezoneFunction());
        builder.Add(new DateTimeConstructorFunction());
        builder.Add(new CurrentDateTimeFunction());
        builder.Add(new CurrentDateFunction());
        builder.Add(new CurrentTimeFunction());
        builder.Add(new ImplicitTimezoneFunction());
        builder.Add(new CivilTimezoneFunction());
        builder.Add(new ParseIetfDateFunction());

        // The functions of XPath 4.0 (#3333): each one is visible in that version only.
        builder.Add(new SecondsFunction());
        builder.Add(new DurationToSecondsFunction());
        builder.Add(new UnixDateTimeFunction());
        builder.Add(new PartsOfDateTimeFunction());
        builder.Add(new BuildDateTimeFunction());
        builder.Add(new DaysInMonthFunction());

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("year-from-dateTime", "xs:integer?");
        builder.Declare("month-from-dateTime", "xs:integer?");
        builder.Declare("day-from-dateTime", "xs:integer?");
        builder.Declare("hours-from-dateTime", "xs:integer?");
        builder.Declare("minutes-from-dateTime", "xs:integer?");
        builder.Declare("seconds-from-dateTime", "xs:decimal?");
        builder.Declare("timezone-from-dateTime", "xs:dayTimeDuration?");
        builder.Declare("year-from-date", "xs:integer?");
        builder.Declare("month-from-date", "xs:integer?");
        builder.Declare("day-from-date", "xs:integer?");
        builder.Declare("timezone-from-date", "xs:dayTimeDuration?");
        builder.Declare("hours-from-time", "xs:integer?");
        builder.Declare("minutes-from-time", "xs:integer?");
        builder.Declare("seconds-from-time", "xs:decimal?");
        builder.Declare("timezone-from-time", "xs:dayTimeDuration?");
        builder.Declare("years-from-duration", "xs:integer?");
        builder.Declare("months-from-duration", "xs:integer?");
        builder.Declare("days-from-duration", "xs:integer?");
        builder.Declare("hours-from-duration", "xs:integer?");
        builder.Declare("minutes-from-duration", "xs:integer?");
        builder.Declare("seconds-from-duration", "xs:decimal?");
        builder.Declare("adjust-dateTime-to-timezone", "xs:dateTime?");
        builder.Declare("adjust-date-to-timezone", "xs:date?");
        builder.Declare("adjust-time-to-timezone", "xs:time?");
        builder.Declare("dateTime", "xs:dateTime?");
        builder.Declare("current-dateTime", "xs:dateTime");
        builder.Declare("current-date", "xs:date");
        builder.Declare("current-time", "xs:time");
        builder.Declare("implicit-timezone", "xs:dayTimeDuration");
        builder.Declare("parse-ietf-date", "xs:dateTime?");
        builder.Declare("civil-timezone", "xs:dayTimeDuration");

        // The signatures of the XPath 4.0 draft (qt4cg/qtspecs f0c99407). The conversion at run time keeps the parameter types of the
        // functions, which accept more: an xs:duration without months for xs:dayTimeDuration. The parameter of fn:seconds stays undeclared,
        // because it takes any number (xs:double included), which a declaration of xs:decimal? would reject statically. The record
        // fn:dateTime-record is declared as map(*), because these declarations bind in an XPath 3.1 context, which has no record types.
        const string Gregorian =
            "(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)";
        builder.Declare("seconds", "xs:dayTimeDuration?");
        builder.Declare("duration-to-seconds", "xs:decimal?");
        builder.DeclareParameter("duration-to-seconds", 0, "xs:dayTimeDuration?", XPathVersionMask.V40);
        builder.Declare("unix-dateTime", "xs:dateTimeStamp");
        builder.DeclareParameter("unix-dateTime", 0, "xs:integer?", XPathVersionMask.V40);
        builder.Declare("parts-of-dateTime", "map(*)?");
        builder.DeclareParameter("parts-of-dateTime", 0, Gregorian + "?", XPathVersionMask.V40);
        builder.Declare("build-dateTime", Gregorian + "?");
        builder.DeclareParameter("build-dateTime", 0, "map(*)?", XPathVersionMask.V40);
        string[] extraction =
        [
            "year-from-dateTime",
            "month-from-dateTime",
            "day-from-dateTime",
            "hours-from-dateTime",
            "minutes-from-dateTime",
            "seconds-from-dateTime",
            "timezone-from-dateTime",
        ];
        foreach (var name in extraction)
        {
            builder.DeclareParameter(name, 0, Gregorian + "?", XPathVersionMask.V40);
        }

        builder.Declare("days-in-month", "xs:integer?");
        builder.DeclareParameter("days-in-month", 0, "(xs:dateTime | xs:date | xs:gYearMonth)?", XPathVersionMask.V40);
    }
}
