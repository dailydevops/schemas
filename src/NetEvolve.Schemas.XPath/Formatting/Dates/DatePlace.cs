namespace NetEvolve.Schemas.XPath.Formatting.Dates;

using System;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.XPath.Functions.DateTime;

/// <summary>
/// The <c>$place</c> argument of <c>format-dateTime</c> (Functions and Operators 3.1, 9.8.4.3): a time zone name recognized by the
/// platform (<see cref="TimeZoneInfo.FindSystemTimeZoneById(string)"/>) moves a <c>xs:dateTime</c> with a time zone to the offset of
/// that zone at that instant and names the zone. No time zone data is shipped: an unknown place, a value without a time zone, a value
/// of another type, or a year outside the range of <see cref="DateTimeOffset"/> keeps the value, which the specification documents as
/// the default behavior.
/// </summary>
internal static class DatePlace
{
    private static readonly CultureInfo EnglishUs = new("en-US");

    /// <summary>Adjusts a value to a place.</summary>
    /// <param name="value">The value.</param>
    /// <param name="place">The place, an IANA time zone name, or <see langword="null"/>.</param>
    /// <param name="xsd11">Whether the years are numbered by XML Schema 1.1, which XPath 4.0 follows.</param>
    /// <param name="zoneName">The abbreviated name of the zone, such as <c>EST</c>, or <see langword="null"/> when none is known.</param>
    /// <returns>The adjusted value, or <paramref name="value"/> when the place is not applied.</returns>
    public static XsdDateTime Apply(in XsdDateTime value, string? place, bool xsd11, out string? zoneName)
    {
        zoneName = null;
        if (
            string.IsNullOrEmpty(place)
            || value.Kind != XsdDateTimeKind.DateTime
            || value.TimezoneOffsetMinutes is null
            || !TryFind(place!, out var zone, out var standard, out var daylight)
        )
        {
            return value;
        }

        var utc = DateTimeValues.Adjust(in value, 0, xsd11);
        if (utc.Year is < 1 or > 9999)
        {
            return value;
        }

        var instant = new DateTimeOffset((int)utc.Year, utc.Month, utc.Day, utc.Hour, utc.Minute, 0, TimeSpan.Zero);
        zoneName = Abbreviate(standard!, daylight!, zone!.IsDaylightSavingTime(instant));
        return DateTimeValues.Adjust(in utc, (int)zone.GetUtcOffset(instant).TotalMinutes, xsd11);
    }

    // The display names are localized by the platform; they are read under en-US, the language the abbreviations derive from. The platform
    // keeps the names it read with the zone, so a zone first resolved here keeps the English names for the process.
    internal static bool TryFind(string place, out TimeZoneInfo? zone, out string? standard, out string? daylight)
    {
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = EnglishUs;
            zone = TimeZoneInfo.FindSystemTimeZoneById(place);
            (standard, daylight) = (zone.StandardName, zone.DaylightName);
            return true;
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            (zone, standard, daylight) = (null, null, null);
            return false;
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    // The platform gives names such as "Eastern Standard Time" (Windows and ICU), "Central European Summer Time", "Romance Standard Time"
    // (Windows), or the abbreviation itself (invariant mode); the abbreviation is the initials, EST, CEST, CET. A name that does not
    // reduce to two to five capital letters has no abbreviation. ponytail: heuristic over the display name, not a table; zones whose
    // English name has no such initials fall back to GMT+hh:mm.
    internal static string? Abbreviate(string standard, string daylight, bool isDaylightSaving)
    {
        var name = isDaylightSaving ? daylight : standard;
        if (name.Length is >= 2 and <= 5 && name.AsSpan().IndexOf(' ') < 0)
        {
            return IsCapitals(name) ? name : null;
        }

        var words = name.Split(' ');
        var romance = words[0] == "Romance";
        var european = romance || (words.Length > 1 && words[1] == "European");
        var builder = new StringBuilder(romance ? "CE" : string.Empty);
        for (var i = romance ? 1 : 0; i < words.Length; i++)
        {
            // "Central European Standard Time" is CET, not CEST, and "Romance Daylight Time" is CEST, not CEDT.
            if (words[i].Length > 0 && !(european && words[i] == "Standard"))
            {
                _ = builder.Append(european && words[i] == "Daylight" ? 'S' : words[i][0]);
            }
        }

        var abbreviation = builder.ToString();
        return abbreviation.Length is >= 2 and <= 5 && IsCapitals(abbreviation) ? abbreviation : null;
    }

    private static bool IsCapitals(string text)
    {
        foreach (var c in text)
        {
            if (c is < 'A' or > 'Z')
            {
                return false;
            }
        }

        return true;
    }
}
