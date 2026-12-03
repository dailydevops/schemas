namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Dates;

using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>An <c>xs:duration</c> as the EXSLT Dates and Times module uses it: a number of months and a number of 100 ns ticks.</summary>
/// <remarks>Limitation: a fraction of a second keeps the 100 ns precision of <see cref="TimeSpan"/>.</remarks>
internal readonly struct ExsltDuration
{
    private static readonly Regex Pattern = new(
        "^(-)?P(?:(\\d+)Y)?(?:(\\d+)M)?(?:(\\d+)D)?(?:T(?:(\\d+)H)?(?:(\\d+)M)?(?:(\\d+(?:\\.\\d+)?)S)?)?$",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1)
    );

    internal ExsltDuration(long months, long ticks)
    {
        Months = months;
        Ticks = ticks;
    }

    /// <summary>Gets the months (years times 12 plus months), negative for a negative duration.</summary>
    internal long Months { get; }

    /// <summary>Gets the days, hours, minutes, and seconds as 100 ns ticks, negative for a negative duration.</summary>
    internal long Ticks { get; }

    /// <summary>Parses a duration string.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The duration.</param>
    /// <returns><see langword="true"/> when the text is a valid duration with at least one component.</returns>
    internal static bool TryParse(string? text, out ExsltDuration value)
    {
        value = default;
        if (string.IsNullOrEmpty(text) || text![text.Length - 1] == 'T')
        {
            return false;
        }

        var match = Pattern.Match(text);
        if (!match.Success || text.Length == (match.Groups[1].Success ? 2 : 1))
        {
            return false;
        }

        try
        {
            var invariant = CultureInfo.InvariantCulture;
            long Number(int group) =>
                match.Groups[group].Success ? long.Parse(match.Groups[group].Value, invariant) : 0;
            var months = checked(Number(2) * 12 + Number(3));
            var seconds = match.Groups[7].Success ? decimal.Parse(match.Groups[7].Value, invariant) : 0m;
            var ticks = checked(
                Number(4) * TimeSpan.TicksPerDay
                + Number(5) * TimeSpan.TicksPerHour
                + Number(6) * TimeSpan.TicksPerMinute
                + (long)(seconds * TimeSpan.TicksPerSecond)
            );
            value = match.Groups[1].Success ? new ExsltDuration(-months, -ticks) : new ExsltDuration(months, ticks);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    /// <summary>Adds two durations.</summary>
    /// <param name="other">The other duration.</param>
    /// <returns>The sum, or <see langword="null"/> when it overflows.</returns>
    internal ExsltDuration? Add(in ExsltDuration other)
    {
        try
        {
            return new ExsltDuration(checked(Months + other.Months), checked(Ticks + other.Ticks));
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    /// <summary>Formats the duration; the months and the ticks must not have opposite signs.</summary>
    /// <returns>The lexical form, or the empty string when the signs differ.</returns>
    internal string Format()
    {
        if ((Months > 0 && Ticks < 0) || (Months < 0 && Ticks > 0))
        {
            return string.Empty;
        }

        var negative = Months < 0 || Ticks < 0;
        var months = Math.Abs(Months);
        var ticks = Ticks == long.MinValue ? long.MaxValue : Math.Abs(Ticks);
        var builder = new StringBuilder();
        if (negative)
        {
            _ = builder.Append('-');
        }

        _ = builder.Append('P');
        Append(builder, months / 12, 'Y');
        Append(builder, months % 12, 'M');
        Append(builder, ticks / TimeSpan.TicksPerDay, 'D');
        ticks %= TimeSpan.TicksPerDay;
        var hours = ticks / TimeSpan.TicksPerHour;
        var minutes = ticks % TimeSpan.TicksPerHour / TimeSpan.TicksPerMinute;
        var seconds = ticks % TimeSpan.TicksPerMinute;
        if (hours + minutes + seconds > 0)
        {
            _ = builder.Append('T');
            Append(builder, hours, 'H');
            Append(builder, minutes, 'M');
            if (seconds > 0)
            {
                var whole = seconds / TimeSpan.TicksPerSecond;
                var fraction = seconds % TimeSpan.TicksPerSecond;
                _ = builder.Append(whole.ToString(CultureInfo.InvariantCulture));
                if (fraction > 0)
                {
                    _ = builder
                        .Append('.')
                        .Append(fraction.ToString("0000000", CultureInfo.InvariantCulture).TrimEnd('0'));
                }

                _ = builder.Append('S');
            }
        }

        return builder.Length == (negative ? 2 : 1) ? "PT0S" : builder.ToString();
    }

    private static void Append(StringBuilder builder, long amount, char designator)
    {
        if (amount > 0)
        {
            _ = builder.Append(amount.ToString(CultureInfo.InvariantCulture)).Append(designator);
        }
    }
}
